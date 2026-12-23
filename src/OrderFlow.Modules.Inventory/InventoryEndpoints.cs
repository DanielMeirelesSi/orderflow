using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Modules.Inventory.Persistence;

namespace OrderFlow.Modules.Inventory;

internal static class InventoryEndpoints
{
    internal static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/inventory").WithTags("Inventory");
        group.MapGet("/products/{productId:guid}", (Guid productId, InventoryStore store, CancellationToken ct) => Guard(async () => Results.Ok(await store.Stock(productId, ct))))
            .Produces<StockResponse>().ProducesProblem(404).ProducesProblem(503);
        group.MapPost("/products/{productId:guid}/receipts", Receive).WithSummary("Receive units. Idempotency-Key is globally unique across Inventory commands.")
            .Produces<StockResponse>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409).ProducesProblem(503);
        group.MapPost("/reservations", Reserve).WithSummary("Reserve available units atomically. Repeated key/content replays the original response.")
            .Produces<ReservationResponse>(201).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409).ProducesProblem(503);
        group.MapGet("/reservations/{id:guid}", (Guid id, InventoryStore store, CancellationToken ct) => Guard(async () => Results.Ok(await store.GetReservation(id, ct))))
            .Produces<ReservationResponse>().ProducesProblem(404).ProducesProblem(503);
        group.MapPost("/reservations/{id:guid}/confirm", Confirm).WithSummary("Confirm an active reservation; replaying the same action never repeats stock effects.")
            .Produces<ReservationResponse>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409).ProducesProblem(503);
        group.MapPost("/reservations/{id:guid}/cancel", Cancel).WithSummary("Cancel an active reservation and release units.")
            .Produces<ReservationResponse>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(409).ProducesProblem(503);
        group.MapGet("/products/{productId:guid}/reservations", Reservations)
            .Produces<InventoryPage<ReservationResponse>>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(503);
        group.MapGet("/products/{productId:guid}/movements", Movements)
            .Produces<InventoryPage<MovementResponse>>().ProducesProblem(400).ProducesProblem(404).ProducesProblem(503);
    }

    private static Task<IResult> Receive(Guid productId, ReceiptRequest request, [FromHeader(Name = "Idempotency-Key")] string key,
        InventoryStore store, HttpContext context, CancellationToken ct) => Guard(async () => Reply(context, await store.Receive(productId, request.Quantity, key, ct)));

    private static Task<IResult> Reserve(ReservationRequest request, [FromHeader(Name = "Idempotency-Key")] string key,
        InventoryStore store, HttpContext context, CancellationToken ct) => Guard(async () => Reply(context, await store.Reserve(request.ProductId, request.Quantity, key, ct)));

    private static Task<IResult> Confirm(Guid id, [FromHeader(Name = "Idempotency-Key")] string key,
        InventoryStore store, HttpContext context, CancellationToken ct) => Guard(async () => Reply(context, await store.Transition(id, "confirmed", key, ct)));

    private static Task<IResult> Cancel(Guid id, [FromHeader(Name = "Idempotency-Key")] string key,
        InventoryStore store, HttpContext context, CancellationToken ct) => Guard(async () => Reply(context, await store.Transition(id, "cancelled", key, ct)));

    private static IResult Reply(HttpContext context, InventoryReply reply)
    {
        if (reply.Location is not null) context.Response.Headers.Location = reply.Location;
        return Results.Content(reply.Body, "application/json", statusCode: reply.Status);
    }

    private static Task<IResult> Reservations(Guid productId, InventoryStore store, InventoryDbContext db, CancellationToken ct, int page = 1, int pageSize = 20)
        => Guard(async () =>
        {
            var offset = Offset(page, pageSize);
            await store.RequireProduct(productId, ct);
            var query = db.Reservations.AsNoTracking().Where(r => r.ProductId == productId);
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
            var count = await query.CountAsync(ct);
            var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip(offset).Take(pageSize)
                .Select(r => new ReservationResponse(r.Id, r.ProductId, r.Quantity, r.Status, r.CreatedAt)).ToListAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new InventoryPage<ReservationResponse>(items, page, pageSize, count));
        });

    private static Task<IResult> Movements(Guid productId, InventoryStore store, InventoryDbContext db, CancellationToken ct, int page = 1, int pageSize = 20)
        => Guard(async () =>
        {
            var offset = Offset(page, pageSize);
            await store.RequireProduct(productId, ct);
            var query = db.Movements.AsNoTracking().Where(m => m.ProductId == productId);
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
            var count = await query.CountAsync(ct);
            var items = await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Skip(offset).Take(pageSize)
                .Select(m => new MovementResponse(m.Id, m.ProductId, m.ReservationId, m.Kind, m.Quantity, m.PhysicalDelta, m.ReservedDelta, m.CreatedAt)).ToListAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new InventoryPage<MovementResponse>(items, page, pageSize, count));
        });

    private static int Offset(int page, int size)
    {
        if (page < 1 || size is < 1 or > 100 || (long)(page - 1) * size > int.MaxValue)
            throw new InventoryFault(400, "Page must be positive with a supported offset; pageSize must be between 1 and 100.");
        return (page - 1) * size;
    }

    private static async Task<IResult> Guard(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (InventoryFault error) { return Results.Problem(statusCode: error.Status, title: error.Message); }
    }
}
