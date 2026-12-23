namespace OrderFlow.Modules.Inventory;

public static class InventoryRules
{
    public static int Quantity(int? value) => value is > 0 ? value.Value
        : throw new InventoryFault(400, "Quantity must be a positive 32-bit integer.");

    public static string Key(string? value) => value is { Length: > 0 and <= 128 } &&
        value.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '_' or ':' or '-')
        ? value : throw new InventoryFault(400, "Provide one valid Idempotency-Key header (1–128 ASCII letters, digits, '.', '_', ':' or '-').");

    public static bool Transition(string current, string target)
    {
        if (target is not ("confirmed" or "cancelled")) throw new InventoryFault(409, "Invalid reservation transition.");
        if (current == target) return false;
        if (current != "active") throw new InventoryFault(409, "Reservation is already in an incompatible terminal state.");
        return true;
    }
}

public sealed class InventoryFault(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
