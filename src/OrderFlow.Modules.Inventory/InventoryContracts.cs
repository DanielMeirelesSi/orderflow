using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace OrderFlow.Modules.Inventory;

public sealed record ReceiptRequest([property: JsonRequired, Range(1, int.MaxValue)] int Quantity);
public sealed record ReservationRequest([property: JsonRequired] Guid ProductId, [property: JsonRequired, Range(1, int.MaxValue)] int Quantity);
public sealed record StockResponse(Guid ProductId, int Physical, int Reserved, int Available);
public sealed record ReservationResponse(Guid Id, Guid ProductId, int Quantity, string Status, DateTimeOffset CreatedAt);
public sealed record MovementResponse(Guid Id, Guid ProductId, Guid? ReservationId, string Kind, int Quantity, int PhysicalDelta, int ReservedDelta, DateTimeOffset CreatedAt);
public sealed record InventoryPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
internal sealed record InventoryReply(int Status, string Body, string? Location);
