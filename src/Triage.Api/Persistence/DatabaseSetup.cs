using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Triage.Core.Data;
using Triage.Core.Letters;

namespace Triage.Api.Persistence;

public static class DatabaseSetup
{
    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddDbContext<TriageDbContext>(
            (provider, options) =>
                options.UseNpgsql(
                    provider.GetRequiredService<IConfiguration>().GetConnectionString("triage")
                )
        );
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
        return services;
    }

    /// <summary>
    /// Applies migrations and adds any seed letters that are missing. Running this at startup suits a
    /// single-instance demo; a production service would migrate in its deployment pipeline.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TriageDbContext>();
        var data = scope.ServiceProvider.GetRequiredService<SyntheticData>();

        await db.Database.MigrateAsync();

        var existing = await db.Referrals.Select(r => r.Id).ToHashSetAsync();
        db.Referrals.AddRange(
            data.Letters.Values.Where(letter => !existing.Contains(letter.Id))
                .Select(letter => new Referral
                {
                    Id = letter.Id,
                    PatientId = letter.PatientId,
                    Subject = letter.Subject,
                    From = letter.From,
                    ReceivedAt = letter.ReceivedAt,
                    LetterText = letter.Text,
                    Suspicious = LetterScreening.IsSuspicious(letter.Text, null),
                })
        );

        foreach (var old in await db.Referrals.Where(r => r.Suspicious == null).ToListAsync())
        {
            old.Suspicious = LetterScreening.IsSuspicious(old.LetterText, old.HiddenText);
        }

        await db.SaveChangesAsync();
    }
}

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
