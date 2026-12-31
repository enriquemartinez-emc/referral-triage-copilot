using Microsoft.AspNetCore.Mvc;

namespace Triage.Api.Features.Referrals;

public static class ReferralEndpoints
{
    public static void MapReferrals(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/referrals").WithTags("Referrals");
        group.MapGet("/", ListReferrals.HandleAsync).WithName("ListReferrals");
        group.MapGet("/{id}", GetReferral.HandleAsync).WithName("GetReferral");
        group.MapGet("/{id}/history", GetHistory.HandleAsync).WithName("GetReferralHistory");
        group.MapGet("/{id}/pdf", DownloadPdf.HandleAsync).WithName("GetReferralPdf");

        // No antiforgery token: the demo has no login, so there is no session for another site to misuse.
        group
            .MapPost("/", AddReferral.HandleAsync)
            .WithName("AddReferral")
            .WithMetadata(new RequestSizeLimitAttribute(AddReferral.MaxRequestBytes))
            .DisableAntiforgery();
    }
}
