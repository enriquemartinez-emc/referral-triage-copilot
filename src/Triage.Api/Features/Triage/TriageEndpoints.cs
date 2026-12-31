namespace Triage.Api.Features.Triage;

public static class TriageEndpoints
{
    public static void MapTriage(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/referrals/{id}").WithTags("Triage");
        group.MapPost("/triage", StartTriage.HandleAsync).WithName("StartTriage");
        group.MapPost("/decision", DecideReferral.HandleAsync).WithName("DecideReferral");
        group.MapGet("/events", StreamStatus.HandleAsync).WithName("StreamReferralEvents");
    }
}
