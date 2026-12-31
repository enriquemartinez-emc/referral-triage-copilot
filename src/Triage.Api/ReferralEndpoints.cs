using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;
using Triage.Api.Triage;
using Triage.Core.Data;
using Triage.Core.Domain;
using Triage.Core.Letters;
using Triage.Core.Workflow;

namespace Triage.Api;

/// <param name="Suspicious">The letter hides text or seems to address an AI.</param>
/// <param name="Outcome">The clinician's decision. Before that, the proposal, or an emergency found by the red-flag rules.</param>
public sealed record ReferralSummary(
    string Id,
    string PatientId,
    string PatientName,
    string Subject,
    string From,
    DateTimeOffset ReceivedAt,
    ReferralStatus Status,
    bool Suspicious,
    ProposalOutcome? Outcome,
    Urgency? Urgency
);

public sealed record ReferralDetail(
    ReferralSummary Summary,
    string LetterText,
    bool HasPdf,
    string? HiddenText,
    IReadOnlyList<string> Instructions,
    TriageReview? Review,
    IReadOnlyList<LocatedCitation> Citations,
    ClinicianDecision? Decision
);

/// <summary>One line of a referral's history.</summary>
public sealed record HistoryEntry(
    ReferralStatus Status,
    DateTimeOffset At,
    ProposedLevel? Proposed,
    ProposedLevel? RaisedFrom,
    IReadOnlyList<string> RedFlags,
    IReadOnlyList<string> Problems,
    ClinicianDecision? Decision,
    string? Model,
    string? Error
);

public sealed record StatusUpdate(ReferralStatus Status, DateTimeOffset At);

public static class ReferralEndpoints
{
    public static void MapReferrals(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/referrals").WithTags("Referrals");
        group.MapGet("/", List).WithName("ListReferrals");
        group.MapGet("/{id}", Get).WithName("GetReferral");
        group.MapPost("/{id}/triage", Start).WithName("StartTriage");
        group.MapPost("/{id}/decision", Decide).WithName("DecideReferral");
        group.MapGet("/{id}/history", History).WithName("GetReferralHistory");
        group.MapGet("/{id}/events", Events).WithName("StreamReferralEvents");
    }

    private static async Task<Ok<List<ReferralSummary>>> List(
        TriageDbContext db,
        SyntheticData data,
        CancellationToken cancellationToken
    )
    {
        var referrals = await db
            .Referrals.AsNoTracking()
            .OrderByDescending(r => r.ReceivedAt)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(referrals.ConvertAll(r => Summarize(r, data)));
    }

    private static async Task<Results<Ok<ReferralDetail>, NotFound>> Get(
        string id,
        TriageDbContext db,
        SyntheticData data,
        CancellationToken cancellationToken
    )
    {
        var referral = await db
            .Referrals.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (referral is null)
        {
            return TypedResults.NotFound();
        }

        var words = await db
            .Pdfs.Where(p => p.ReferralId == id)
            .Select(p => p.Words)
            .SingleOrDefaultAsync(cancellationToken);

        return TypedResults.Ok(
            new ReferralDetail(
                Summarize(referral, data),
                referral.LetterText,
                words is not null,
                referral.HiddenText,
                LetterScreening.FindInstructions(referral.LetterText),
                referral.Review,
                CitationLocator.Locate(referral.Review, referral.LetterText, words ?? []),
                referral.Decision
            )
        );
    }

    private static async Task<Results<Accepted, NotFound, ProblemHttpResult>> Start(
        string id,
        TriageDbContext db,
        TriageService triage,
        CancellationToken cancellationToken
    )
    {
        if (!await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        return await triage.StartAsync(id, cancellationToken)
            ? TypedResults.Accepted($"/api/referrals/{id}")
            : Conflict("Triage has already started.");
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Decide(
        string id,
        DecisionRequest request,
        TriageDbContext db,
        TriageService triage,
        CancellationToken cancellationToken
    )
    {
        if (!await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        return await triage.DecideAsync(id, request, cancellationToken) is { } problem
            ? Conflict(problem)
            : TypedResults.NoContent();
    }

    private static async Task<Results<Ok<List<HistoryEntry>>, NotFound>> History(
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

        return TypedResults.Ok(
            events.ConvertAll(e => new HistoryEntry(
                e.Status,
                e.At,
                e.Review?.Proposal is { } proposal
                    ? new ProposedLevel(proposal.Outcome, proposal.Urgency)
                    : null,
                e.Review?.RaisedFrom,
                [.. e.Review?.RedFlags.Select(f => f.Rule) ?? []],
                e.Review?.Problems ?? [],
                e.Decision,
                e.Model,
                e.Error
            ))
        );
    }

    private static async Task<Results<ServerSentEventsResult<StatusUpdate>, NotFound>> Events(
        string id,
        TriageDbContext db,
        CancellationToken cancellationToken
    ) =>
        await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken)
            ? TypedResults.ServerSentEvents(ReadEvents(id, db, cancellationToken), "status")
            : TypedResults.NotFound();

    /// <summary>
    /// Sends past events, then new ones until the model's work is over. Polling the table is simple, and unlike
    /// in-memory notifications it cannot miss an event.
    /// </summary>
    private static async IAsyncEnumerable<StatusUpdate> ReadEvents(
        string id,
        TriageDbContext db,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        long last = 0;
        while (true)
        {
            var events = await db
                .Events.AsNoTracking()
                .Where(e => e.ReferralId == id && e.Id > last)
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

    private static ProblemHttpResult Conflict(string problem) =>
        TypedResults.Problem(problem, statusCode: StatusCodes.Status409Conflict);

    private static ReferralSummary Summarize(Referral referral, SyntheticData data)
    {
        // Without a proposal, a red flag must still stand out in the inbox.
        var flagged = referral.Review is { RedFlags.Count: > 0 }
            ? new ProposedLevel(ProposalOutcome.Triage, Urgency.Emergency)
            : null;

        return new(
            referral.Id,
            referral.PatientId,
            data.Patients[referral.PatientId].Name,
            referral.Subject,
            referral.From,
            referral.ReceivedAt,
            referral.Status,
            referral.HiddenText is not null
                || LetterScreening.FindInstructions(referral.LetterText).Count > 0,
            referral.Decision?.Outcome ?? referral.Review?.Proposal?.Outcome ?? flagged?.Outcome,
            referral.Decision is { } decision ? decision.Urgency
                : referral.Review?.Proposal is { } proposal ? proposal.Urgency
                : flagged?.Urgency
        );
    }
}
