using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;

namespace Triage.Api.Features.Triage.Agent;

/// <summary>Runs one proposal at a time, which also keeps us within the free quota's rate limit.</summary>
public sealed class TriageWorker(
    TriageQueue queue,
    IServiceScopeFactory scopes,
    ILogger<TriageWorker> logger
) : BackgroundService
{
    private static readonly ActivitySource Source = new("Triage.Workflow");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueUnfinishedAsync(stoppingToken);

        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            using var activity = Source.StartActivity(
                "propose triage",
                ActivityKind.Internal,
                job.Parent
            );
            activity?.SetTag("referral.id", job.ReferralId);

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope
                    .ServiceProvider.GetRequiredService<TriageService>()
                    .ProposeAsync(job.ReferralId, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // One bad referral must not stop the others.
                activity?.SetStatus(ActivityStatusCode.Error);
                logger.LogError(
                    "Triage job for referral {ReferralId} failed with {ErrorType}",
                    job.ReferralId,
                    e.GetType().Name
                );
            }
        }
    }

    private async Task RequeueUnfinishedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var unfinished = await scope
            .ServiceProvider.GetRequiredService<TriageDbContext>()
            .Referrals.Where(r => r.Status == ReferralStatus.Processing)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
        unfinished.ForEach(queue.Add);
    }
}
