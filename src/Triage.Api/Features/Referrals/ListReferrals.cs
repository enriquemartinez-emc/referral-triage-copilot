using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Features.Referrals.Responses;
using Triage.Api.Persistence;
using Triage.Core.Data;

namespace Triage.Api.Features.Referrals;

/// <param name="Total">The number of referrals on all pages.</param>
public sealed record ReferralPage(IReadOnlyList<ReferralSummary> Items, int Total);

/// <summary>The inbox, newest first.</summary>
internal static class ListReferrals
{
    public static async Task<Ok<ReferralPage>> HandleAsync(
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
}
