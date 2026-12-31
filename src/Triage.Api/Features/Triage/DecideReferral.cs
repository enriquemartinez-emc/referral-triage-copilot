using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Triage;

/// <summary>A clinician's answer. An approval needs only the action; the server uses the stored proposal.</summary>
public sealed record DecisionRequest(
    DecisionAction Action,
    ProposalOutcome? Outcome,
    Urgency? Urgency,
    string? Reason
) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Action))
        {
            yield return new("Approve or override.", [nameof(Action)]);
        }

        if (Action == DecisionAction.Approve)
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(Reason))
        {
            yield return new("Give a reason for overriding.", [nameof(Reason)]);
        }

        var known =
            Outcome is { } outcome
            && Enum.IsDefined(outcome)
            && (Urgency is not { } urgency || Enum.IsDefined(urgency));
        if (!known || (Outcome == ProposalOutcome.Triage) != (Urgency is not null))
        {
            yield return new(
                "Choose an urgency, or say that more information is needed.",
                [nameof(Urgency)]
            );
        }
    }
}

/// <summary>Saves the clinician's decision.</summary>
internal static class DecideReferral
{
    public static async Task<
        Results<NoContent, ValidationProblem, NotFound, ProblemHttpResult>
    > HandleAsync(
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
