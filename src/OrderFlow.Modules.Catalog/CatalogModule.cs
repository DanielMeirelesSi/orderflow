using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderFlow.Modules.Catalog.Persistence;
using OrderFlow.Modules.Catalog.Products;

namespace OrderFlow.Modules.Catalog;

public static class CatalogModule
{
    public static IServiceCollection AddCatalog(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<ICatalogProducts, CatalogProducts>();
        return services;
    }

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder routes) => ProductEndpoints.Map(routes);
}
