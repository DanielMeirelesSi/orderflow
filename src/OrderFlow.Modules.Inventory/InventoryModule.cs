using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderFlow.Modules.Inventory.Persistence;

namespace OrderFlow.Modules.Inventory;

public static class InventoryModule
{
    public static IServiceCollection AddInventory(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<InventoryDbContext>(options => options.UseNpgsql(connectionString, pg => pg.MigrationsHistoryTable("__InventoryMigrationsHistory")));
        services.AddScoped<InventoryStore>();
        return services;
    }

    public static void MapInventoryEndpoints(this IEndpointRouteBuilder routes) => InventoryEndpoints.Map(routes);
}
