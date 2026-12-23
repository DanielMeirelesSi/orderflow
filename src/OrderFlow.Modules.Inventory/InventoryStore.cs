using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderFlow.Modules.Catalog;
using OrderFlow.Modules.Inventory.Persistence;

namespace OrderFlow.Modules.Inventory;

internal sealed class InventoryStore(InventoryDbContext db, ICatalogProducts products)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal async Task RequireProduct(Guid id, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var open = connection.State != System.Data.ConnectionState.Open;
        try
        {
            if (open) await db.Database.OpenConnectionAsync(ct);
            if (!await products.Exists(id, connection, db.Database.CurrentTransaction?.GetDbTransaction(), ct))
                throw new InventoryFault(404, "Product not found.");
        }
        finally { if (open) await db.Database.CloseConnectionAsync(); }
    }

    internal async Task<StockResponse> Stock(Guid productId, CancellationToken ct)
    {
        await RequireProduct(productId, ct);
        var value = await db.Stock.AsNoTracking().SingleOrDefaultAsync(s => s.ProductId == productId, ct);
        return value is null ? new(productId, 0, 0, 0) : new(productId, value.Physical, value.Reserved, value.Physical - value.Reserved);
    }

    internal async Task<ReservationResponse> GetReservation(Guid id, CancellationToken ct)
    {
        var value = await db.Reservations.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new InventoryFault(404, "Reservation not found.");
        return Response(value);
    }

    internal async Task<InventoryReply> Receive(Guid product, int? requested, string key, CancellationToken ct)
    {
        var quantity = InventoryRules.Quantity(requested);
        return await Execute(key, FormattableString.Invariant($"receipt:{product:D}:{quantity}"), async () =>
        {
            await EnsureBalance(product, ct);
            var affected = await db.Stock.Where(s => s.ProductId == product && s.Physical <= int.MaxValue - quantity)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.Physical, s => s.Physical + quantity), ct);
            if (affected != 1) throw new InventoryFault(409, "Stock capacity exceeded.");
            Movement(product, null, "receipt", quantity, quantity, 0);
            return (200, (object)await Stock(product, ct), (string?)null);
        }, ct);
    }

    internal async Task<InventoryReply> Reserve(Guid product, int? requested, string key, CancellationToken ct)
    {
        var quantity = InventoryRules.Quantity(requested);
        return await Execute(key, FormattableString.Invariant($"reserve:{product:D}:{quantity}"), async () =>
        {
            await EnsureBalance(product, ct);
            var affected = await db.Stock.Where(s => s.ProductId == product && s.Physical - s.Reserved >= quantity)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.Reserved, s => s.Reserved + quantity), ct);
            if (affected != 1) throw new InventoryFault(409, "Insufficient available stock.");
            var reservation = new Reservation { Id = Guid.NewGuid(), ProductId = product, Quantity = quantity, CreatedAt = DateTimeOffset.UtcNow };
            db.Reservations.Add(reservation);
            Movement(product, reservation.Id, "reserved", quantity, 0, quantity);
            return (201, (object)Response(reservation), $"/api/inventory/reservations/{reservation.Id}");
        }, ct);
    }

    internal Task<InventoryReply> Transition(Guid id, string target, string key, CancellationToken ct)
        => Execute(key, $"{target}:{id:D}", async () =>
        {
            var reservation = await GetReservation(id, ct);
            if (InventoryRules.Transition(reservation.Status, target))
            {
                var affected = await db.Reservations.Where(r => r.Id == id && r.Status == "active")
                    .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Status, target), ct);
                if (affected == 0)
                {
                    reservation = await GetReservation(id, ct);
                    InventoryRules.Transition(reservation.Status, target);
                }
                else
                {
                    var quantity = reservation.Quantity;
                    var physicalDelta = target == "confirmed" ? -quantity : 0;
                    var updated = await db.Stock.Where(s => s.ProductId == reservation.ProductId && s.Reserved >= quantity && s.Physical >= quantity)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.Physical, s => s.Physical + physicalDelta)
                            .SetProperty(s => s.Reserved, s => s.Reserved - quantity), ct);
                    if (updated != 1) throw new InventoryFault(409, "Stock does not match the reservation.");
                    Movement(reservation.ProductId, id, target, quantity, physicalDelta, -quantity);
                    reservation = reservation with { Status = target };
                }
            }
            return (200, (object)reservation, (string?)null);
        }, ct);

    private async Task EnsureBalance(Guid product, CancellationToken ct)
    {
        await RequireProduct(product, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO inventory_stock (product_id,physical,reserved) VALUES ({product},0,0) ON CONFLICT DO NOTHING", ct);
    }

    private async Task<InventoryReply> Execute(string key, string fingerprint, Func<Task<(int Status, object Body, string? Location)>> action, CancellationToken ct)
    {
        key = InventoryRules.Key(key);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO inventory_operations (key,fingerprint) VALUES ({key},{fingerprint}) ON CONFLICT DO NOTHING", ct);
        var receipt = await db.Operations.SingleAsync(o => o.Key == key, ct);
        if (inserted == 0)
        {
            if (receipt.Fingerprint != fingerprint) throw new InventoryFault(409, "Idempotency key was already used for different content.");
            if (receipt.ResponseStatus is null || receipt.ResponseBody is null) throw new InvalidOperationException("Incomplete operation receipt.");
            await transaction.CommitAsync(ct);
            return new(receipt.ResponseStatus.Value, receipt.ResponseBody, receipt.Location);
        }
        var result = await action();
        receipt.ResponseStatus = result.Status;
        receipt.ResponseBody = JsonSerializer.Serialize(result.Body, JsonOptions);
        receipt.Location = result.Location;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(result.Status, receipt.ResponseBody, result.Location);
    }

    private void Movement(Guid product, Guid? reservation, string kind, int quantity, int physical, int reserved)
        => db.Movements.Add(new StockMovement
        {
            Id = Guid.NewGuid(),
            ProductId = product,
            ReservationId = reservation,
            Kind = kind,
            Quantity = quantity,
            PhysicalDelta = physical,
            ReservedDelta = reserved,
            CreatedAt = DateTimeOffset.UtcNow
        });

    private static ReservationResponse Response(Reservation value) => new(value.Id, value.ProductId, value.Quantity, value.Status, value.CreatedAt);
}
