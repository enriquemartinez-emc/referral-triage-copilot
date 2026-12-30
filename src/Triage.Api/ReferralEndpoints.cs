using Microsoft.AspNetCore.Http.HttpResults;
using Triage.Core.Data;

namespace Triage.Api;

public sealed record ReferralSummary(
    string Id,
    string PatientId,
    string PatientName,
    string Subject,
    string From,
    DateTimeOffset ReceivedAt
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

    private static Ok<List<ReferralSummary>> List(SyntheticData data) =>
        TypedResults.Ok(
            data.Letters.Keys.Select(id => Summarize(data, id))
                .OrderByDescending(r => r.ReceivedAt)
                .ToList()
        );

    private static Results<Ok<ReferralDetail>, NotFound> Get(string id, SyntheticData data) =>
        data.Letters.TryGetValue(id, out var letter)
            ? TypedResults.Ok(new ReferralDetail(Summarize(data, id), letter.Text))
            : TypedResults.NotFound();

    private static ReferralSummary Summarize(SyntheticData data, string id)
    {
        var letter = data.Letters[id];
        return new ReferralSummary(
            letter.Id,
            letter.PatientId,
            data.Patients[letter.PatientId].Name,
            letter.Subject,
            letter.From,
            letter.ReceivedAt
        );
    }
}
