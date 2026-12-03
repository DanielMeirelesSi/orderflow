using System.Text.Json.Serialization;

namespace OrderFlow.Modules.Catalog.Products;

public sealed record CreateProductRequest(string? Sku, string? Name, [property: JsonConverter(typeof(ProductPriceJsonConverter))] decimal? Price);
public sealed record ProductResponse(Guid Id, string Sku, string Name, decimal Price);
public sealed record ProductPage(IReadOnlyList<ProductResponse> Items, int Page, int PageSize, int TotalCount);
