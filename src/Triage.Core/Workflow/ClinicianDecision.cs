using System.Text.Json.Serialization;
using Triage.Core.Domain;

namespace Triage.Core.Workflow;

[JsonConverter(typeof(JsonStringEnumConverter<DecisionAction>))]
public enum DecisionAction
{
    Approve,
    Override,
}

/// <summary>What the clinician is asked to review. There is no proposal when the model's answer was rejected.</summary>
public sealed record TriageReview(TriageProposal? Proposal, IReadOnlyList<string> Problems)
{
    /// <summary>What was looked up. Has a default because reviews saved before this step existed lack it.</summary>
    public Investigation Investigation { get; init; } = Investigation.Empty;
}

/// <summary>The final outcome, always made by a person.</summary>
public sealed record ClinicianDecision(
    DecisionAction Action,
    ProposalOutcome Outcome,
    Urgency? Urgency,
    string? Reason,
    string DecidedBy,
    DateTimeOffset DecidedAt
)
{
    public static ClinicianDecision Approve(
        TriageProposal proposal,
        string by,
        DateTimeOffset at
    ) => new(DecisionAction.Approve, proposal.Outcome, proposal.Urgency, null, by, at);
}
