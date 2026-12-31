using System.Text.Json.Serialization;
using Triage.Core.Domain;
using Triage.Core.Safety;

namespace Triage.Core.Workflow;

[JsonConverter(typeof(JsonStringEnumConverter<DecisionAction>))]
public enum DecisionAction
{
    Approve,
    Override,
}

/// <summary>What the clinician is asked to review.</summary>
/// <param name="Proposal">Null when the model's answer was rejected. Its urgency includes any raise by a red flag.</param>
public sealed record TriageReview(TriageProposal? Proposal, IReadOnlyList<string> Problems)
{
    /// <summary>What was looked up. Has a default because reviews saved before this step existed lack it.</summary>
    public Investigation Investigation { get; init; } = Investigation.Empty;

    /// <summary>What each step cost, in order. Empty for reviews saved before this was kept.</summary>
    public IReadOnlyList<TriageStep> Steps { get; init; } = [];

    /// <summary>Emergencies found by plain code, whatever the model said.</summary>
    public IReadOnlyList<RedFlag> RedFlags { get; init; } = [];

    /// <summary>What the model proposed, when a red flag raised it. Otherwise null.</summary>
    public ProposedLevel? RaisedFrom { get; init; }

    /// <summary>Every red flag is an emergency, the highest level, so this can never lower a proposal.</summary>
    public TriageReview WithRedFlags(IReadOnlyList<RedFlag> flags)
    {
        var flagged = this with { RedFlags = flags };
        return flags.Count == 0 || Proposal is null or { Urgency: Domain.Urgency.Emergency }
            ? flagged
            : flagged with
            {
                Proposal = Proposal with
                {
                    Outcome = ProposalOutcome.Triage,
                    Urgency = Domain.Urgency.Emergency,
                },
                RaisedFrom = new ProposedLevel(Proposal.Outcome, Proposal.Urgency),
            };
    }
}

public sealed record ProposedLevel(ProposalOutcome Outcome, Urgency? Urgency);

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
