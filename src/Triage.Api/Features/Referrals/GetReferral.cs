using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Features.Referrals.Responses;
using Triage.Api.Persistence;
using Triage.Core.Data;
using Triage.Core.Letters;

namespace Triage.Api.Features.Referrals;

public sealed record ReferralDetail(
    ReferralSummary Summary,
    string LetterText,
    bool HasPdf,
    string? HiddenText,
    IReadOnlyList<string> Instructions,
    ReviewResponse? Review,
    IReadOnlyList<LocatedCitation> Citations,
    DecisionResponse? Decision
);

/// <summary>One referral with everything the clinician needs to decide.</summary>
internal static class GetReferral
{
    public static async Task<Results<Ok<ReferralDetail>, NotFound>> HandleAsync(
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
}
