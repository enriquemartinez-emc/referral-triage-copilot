using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;
using Triage.Api.Triage;
using Triage.Core.Data;
using Triage.Core.Letters;

namespace Triage.Api.Referrals;

/// <summary>Reading referrals, and moving them through triage.</summary>
public static class ReferralEndpoints
{
    public static void MapReferrals(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/referrals").WithTags("Referrals");
        group.MapGet("/", List).WithName("ListReferrals");
        group.MapGet("/{id}", Get).WithName("GetReferral");
        group.MapGet("/{id}/history", History).WithName("GetReferralHistory");
        group.MapGet("/{id}/events", Events).WithName("StreamReferralEvents");
        group.MapPost("/{id}/triage", Start).WithName("StartTriage");
        group.MapPost("/{id}/decision", Decide).WithName("DecideReferral");
        group.MapLetters();
    }

    private static async Task<Ok<ReferralPage>> List(
        TriageDbContext db,
        SyntheticData data,
        CancellationToken cancellationToken,
        [Range(1, 100_000)] int page = 1,
        [Range(1, 100)] int pageSize = 25
    )
    {
        // Only the columns the inbox shows: letters and reviews are large.
        var rows = await db
            .Referrals.OrderByDescending(r => r.ReceivedAt)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.PatientId,
                r.Subject,
                r.From,
                r.ReceivedAt,
                r.Status,
                r.Suspicious,
                r.Outcome,
                r.Urgency,
            })
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(
            new ReferralPage(
                rows.ConvertAll(r => new ReferralSummary(
                    r.Id,
                    r.PatientId,
                    data.Patients[r.PatientId].Name,
                    r.Subject,
                    r.From,
                    r.ReceivedAt,
                    r.Status,
                    r.Suspicious ?? false,
                    r.Outcome,
                    r.Urgency
                )),
                await db.Referrals.CountAsync(cancellationToken)
            )
        );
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
                new ReferralSummary(
                    referral.Id,
                    referral.PatientId,
                    data.Patients[referral.PatientId].Name,
                    referral.Subject,
                    referral.From,
                    referral.ReceivedAt,
                    referral.Status,
                    referral.Suspicious ?? false,
                    referral.Outcome,
                    referral.Urgency
                ),
                referral.LetterText,
                words is not null,
                referral.HiddenText,
                LetterScreening.FindInstructions(referral.LetterText),
                referral.Review is { } review ? ReviewResponse.From(review) : null,
                CitationLocator.Locate(referral.Review, referral.LetterText, words ?? []),
                DecisionResponse.From(referral.Decision)
            )
        );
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

        return TypedResults.Ok(events.ConvertAll(HistoryEntry.From));
    }

    private static async Task<Results<ServerSentEventsResult<StatusUpdate>, NotFound>> Events(
        string id,
        TriageDbContext db,
        CancellationToken cancellationToken
    ) =>
        await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken)
            ? TypedResults.ServerSentEvents(
                StatusStream.ReadAsync(id, db, cancellationToken),
                "status"
            )
            : TypedResults.NotFound();

    private static async Task<Results<Accepted, NotFound, ProblemHttpResult>> Start(
        string id,
        TriageService triage,
        CancellationToken cancellationToken
    ) =>
        await triage.StartAsync(id, cancellationToken) switch
        {
            StartResult.Started => TypedResults.Accepted($"/api/referrals/{id}"),
            StartResult.NotFound => TypedResults.NotFound(),
            _ => Conflict("Triage has already started."),
        };

    private static async Task<
        Results<NoContent, ValidationProblem, NotFound, ProblemHttpResult>
    > Decide(
        string id,
        DecisionRequest request,
        TriageService triage,
        CancellationToken cancellationToken
    ) =>
        await triage.DecideAsync(id, request, cancellationToken) switch
        {
            DecisionResult.Saved => TypedResults.NoContent(),
            DecisionResult.NotFound => TypedResults.NotFound(),
            DecisionResult.NothingToApprove => Conflict(
                "There is no valid proposal to approve. Enter your own decision."
            ),
            DecisionResult.Changed => Conflict(
                "This referral has changed in the meantime. Reload it and try again."
            ),
            _ => Conflict("This referral is not waiting for a decision."),
        };

    private static ProblemHttpResult Conflict(string problem) =>
        TypedResults.Problem(problem, statusCode: StatusCodes.Status409Conflict);
}
