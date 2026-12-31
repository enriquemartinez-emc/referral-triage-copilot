using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Triage.Api.Persistence;

public sealed class DatabaseHealthCheck(TriageDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    ) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy();
}
