namespace OrderFlow.Modules.Catalog.Products;

public sealed class Product
{
    public Guid Id { get; private set; }
    public string Sku { get; private set; } = "";
    public string Name { get; private set; } = "";
    public decimal Price { get; private set; }

    public static Product Create(string? sku, string? name, decimal? price)
    {
        var normalizedSku = sku?.Trim().ToUpperInvariant() ?? "";
        var normalizedName = name?.Trim() ?? "";
        var errors = new Dictionary<string, string[]>();
        if (normalizedSku.Length is < 1 or > 32 ||
            !IsAsciiLetterOrDigit(normalizedSku[0]) ||
            normalizedSku.Any(c => !IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
            errors["sku"] = ["SKU must contain 1–32 ASCII letters, digits, underscores or hyphens, starting with a letter or digit."];
        if (normalizedName.Length is < 1 or > 120 || normalizedName.Contains('\0'))
            errors["name"] = ["Name must contain 1–120 characters after trimming and cannot contain NUL."];
        if (price is null or < 0.01m or > 99999999.99m || decimal.Round(price.Value, 2) != price.Value)
            errors["price"] = ["Price must be between 0.01 and 99999999.99 BRL with at most two decimal places."];
        if (errors.Count > 0)
            throw new ProductValidationException(errors);
        return new Product { Id = Guid.NewGuid(), Sku = normalizedSku, Name = normalizedName, Price = price!.Value };
    }

    private static bool IsAsciiLetterOrDigit(char value) => value is >= 'A' and <= 'Z' or >= '0' and <= '9';
}

public sealed class ProductValidationException(Dictionary<string, string[]> errors) : Exception("Invalid product.")
{
    public Dictionary<string, string[]> Errors { get; } = errors;
}
