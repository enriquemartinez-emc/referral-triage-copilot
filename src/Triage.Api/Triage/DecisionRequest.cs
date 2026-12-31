using System.ComponentModel.DataAnnotations;
using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.Api.Triage;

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
