using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderFlow.Modules.Catalog.Persistence;

namespace OrderFlow.Modules.Catalog.Products;

internal static class ProductEndpoints
{
    internal static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/products").WithTags("Products");
        group.MapPost("", Create).Produces<ProductResponse>(201).ProducesValidationProblem().ProducesProblem(409).ProducesProblem(503);
        group.MapGet("", List).Produces<ProductPage>().ProducesValidationProblem().ProducesProblem(503);
        group.MapGet("/{id:guid}", Get).Produces<ProductResponse>().ProducesProblem(404).ProducesProblem(503);
    }

    private static async Task<IResult> Create(CreateProductRequest request, CatalogDbContext db, CancellationToken cancellationToken)
    {
        Product product;
        try { product = Product.Create(request.Sku, request.Name, request.Price); }
        catch (ProductValidationException error) { return Results.ValidationProblem(error.Errors); }
        db.Products.Add(product);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_products_sku" })
        {
            return Results.Problem(statusCode: 409, title: "SKU already exists.");
        }
        return Results.Created($"/api/products/{product.Id}", ToResponse(product));
    }

    private static async Task<IResult> Get(Guid id, CatalogDbContext db, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        return product is null ? Results.Problem(statusCode: 404, title: "Product not found.") : Results.Ok(ToResponse(product));
    }

    private static async Task<IResult> List(CatalogDbContext db, CancellationToken cancellationToken, int page = 1, int pageSize = 20)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["page"] = ["Page must be positive with a supported offset; pageSize must be between 1 and 100."] });
        var count = await db.Products.CountAsync(cancellationToken);
        var items = await db.Products.AsNoTracking().OrderBy(p => p.Sku).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new ProductResponse(p.Id, p.Sku, p.Name, p.Price)).ToListAsync(cancellationToken);
        return Results.Ok(new ProductPage(items, page, pageSize, count));
    }

    private static ProductResponse ToResponse(Product product) => new(product.Id, product.Sku, product.Name, product.Price);
}
