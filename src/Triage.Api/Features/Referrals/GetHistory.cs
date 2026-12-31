using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Features.Referrals.Responses;
using Triage.Api.Persistence;

namespace Triage.Api.Features.Referrals;

/// <summary>One line of a referral's history.</summary>
public sealed record HistoryEntry(
    ReferralStatus Status,
    DateTimeOffset At,
    LevelResponse? Proposed,
    LevelResponse? RaisedFrom,
    IReadOnlyList<string> RedFlags,
    IReadOnlyList<string> Problems,
    DecisionResponse? Decision,
    string? Model,
    string? Error
)
{
    public static HistoryEntry From(TriageEvent item) =>
        new(
            item.Status,
            item.At,
            item.Review?.Proposal is { } proposal
                ? new LevelResponse(proposal.Outcome, proposal.Urgency)
                : null,
            LevelResponse.From(item.Review?.RaisedFrom),
            [.. item.Review?.RedFlags.Select(f => f.Rule) ?? []],
            item.Review?.Problems ?? [],
            DecisionResponse.From(item.Decision),
            item.Model,
            item.Error
        );
}

/// <summary>Every step of one referral, oldest first.</summary>
internal static class GetHistory
{
    public static async Task<Results<Ok<List<HistoryEntry>>, NotFound>> HandleAsync(
        string id,
        TriageDbContext db,
        CancellationToken cancellationToken
    )
    {
        if (!await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var events = await db
            .Events.AsNoTracking()
            .Where(e => e.ReferralId == id)
            .OrderBy(e => e.Id)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(events.ConvertAll(HistoryEntry.From));
    }
}
