using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;

namespace Triage.Api.Referrals;

internal static class StatusStream
{
    /// <summary>
    /// Sends past events, then new ones until the model's work is over. Polling the table is simple, and unlike
    /// in-memory notifications it cannot miss an event.
    /// </summary>
    public static async IAsyncEnumerable<StatusUpdate> ReadAsync(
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
