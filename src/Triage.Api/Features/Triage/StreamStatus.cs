using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;

namespace Triage.Api.Features.Triage;

public sealed record StatusUpdate(ReferralStatus Status, DateTimeOffset At);

/// <summary>Tells the browser when the status changes, as server-sent events.</summary>
internal static class StreamStatus
{
    public static async Task<Results<ServerSentEventsResult<StatusUpdate>, NotFound>> HandleAsync(
        string id,
        TriageDbContext db,
        CancellationToken cancellationToken
    ) =>
        await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken)
            ? TypedResults.ServerSentEvents(ReadAsync(id, db, cancellationToken), "status")
            : TypedResults.NotFound();

    /// <summary>
    /// Sends past events, then new ones until the model's work is over. Polling the table is simple, and unlike
    /// in-memory notifications it cannot miss an event.
    /// </summary>
    private static async IAsyncEnumerable<StatusUpdate> ReadAsync(
        string id,
        TriageDbContext db,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        long last = 0;
        while (true)
        {
            var events = await db
                .Events.Where(e => e.ReferralId == id && e.Id > last)
                .OrderBy(e => e.Id)
                .Select(e => new
                {
                    e.Id,
                    e.Status,
                    e.At,
                })
                .ToListAsync(cancellationToken);
            foreach (var item in events)
            {
                last = item.Id;
                yield return new StatusUpdate(item.Status, item.At);
            }

            if (events is not [] && events[^1].Status != ReferralStatus.Processing)
            {
                yield break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }
    }
}
