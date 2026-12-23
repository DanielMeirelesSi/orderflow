using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrderFlow.Modules.Inventory.Persistence;

namespace OrderFlow.Api;

internal sealed class InventoryReadiness(InventoryDbContext db, ILogger<InventoryReadiness> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var expected = db.Database.GetMigrations().ToArray();
            var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
            if (expected.Length == 0 || !expected.SequenceEqual(applied))
                return HealthCheckResult.Unhealthy("Inventory schema is not current.");
            await db.Stock.AsNoTracking().Take(1).ToListAsync(cancellationToken);
            await db.Reservations.AsNoTracking().Take(1).ToListAsync(cancellationToken);
            await db.Movements.AsNoTracking().Take(1).ToListAsync(cancellationToken);
            await db.Operations.AsNoTracking().Take(1).ToListAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning("Inventory readiness failed ({ErrorType}).", error.GetType().Name);
            return HealthCheckResult.Unhealthy("Inventory is unavailable.");
        }
    }
}
