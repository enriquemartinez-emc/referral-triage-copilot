using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;
using Triage.Core.Data;

namespace Triage.Api;

public sealed record ReferralSummary(
    string Id,
    string PatientId,
    string PatientName,
    string Subject,
    string From,
    DateTimeOffset ReceivedAt,
    ReferralStatus Status
);

public sealed record ReferralDetail(ReferralSummary Summary, string LetterText);

public static class ReferralEndpoints
{
    public static void MapReferrals(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/referrals").WithTags("Referrals");
        group.MapGet("/", List).WithName("ListReferrals");
        group.MapGet("/{id}", Get).WithName("GetReferral");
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

        return referral is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(new ReferralDetail(Summarize(referral, data), referral.LetterText));
    }

    private static ReferralSummary Summarize(Referral referral, SyntheticData data) =>
        new(
            referral.Id,
            referral.PatientId,
            data.Patients[referral.PatientId].Name,
            referral.Subject,
            referral.From,
            referral.ReceivedAt,
            referral.Status
        );
}
