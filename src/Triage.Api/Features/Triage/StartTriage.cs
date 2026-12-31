using Microsoft.AspNetCore.Http.HttpResults;

namespace Triage.Api.Features.Triage;

/// <summary>Asks for a proposal. The work itself happens in the background.</summary>
internal static class StartTriage
{
    public static async Task<Results<Accepted, NotFound, ProblemHttpResult>> HandleAsync(
        string id,
        TriageService triage,
        CancellationToken cancellationToken
    ) =>
        await triage.StartAsync(id, cancellationToken) switch
        {
            StartResult.Started => TypedResults.Accepted($"/api/referrals/{id}"),
            StartResult.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem(
                "Triage has already started.",
                statusCode: StatusCodes.Status409Conflict
            ),
        };
}
