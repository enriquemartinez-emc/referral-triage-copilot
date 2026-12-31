using System.Diagnostics;
using System.Threading.Channels;

namespace Triage.Api.Features.Triage.Agent;

/// <param name="Parent">Links the background work to the request that started it, giving one trace per referral.</param>
public sealed record TriageJob(string ReferralId, ActivityContext Parent);

/// <summary>Work waiting for the model. Lost on restart, so startup puts unfinished referrals back.</summary>
public sealed class TriageQueue
{
    private readonly Channel<TriageJob> _jobs = Channel.CreateUnbounded<TriageJob>();

    public void Add(string referralId) =>
        _jobs.Writer.TryWrite(new TriageJob(referralId, Activity.Current?.Context ?? default));

    public IAsyncEnumerable<TriageJob> ReadAllAsync(CancellationToken cancellationToken) =>
        _jobs.Reader.ReadAllAsync(cancellationToken);
}
