using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrderFlow.Modules.Catalog.Persistence;

namespace OrderFlow.Api;

internal sealed class CatalogReadiness(CatalogDbContext db, ILogger<CatalogReadiness> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var expected = db.Database.GetMigrations().ToArray();
            var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
            if (expected.Length == 0 || !expected.SequenceEqual(applied))
                return HealthCheckResult.Unhealthy("Catalog schema is not current.");
            await db.Products.AsNoTracking().Select(p => new { p.Id, p.Sku, p.Name, p.Price }).Take(1).ToListAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning("Catalog readiness failed ({ErrorType}).", error.GetType().Name);
            return HealthCheckResult.Unhealthy("Catalog is unavailable.");
        }
    }
}
