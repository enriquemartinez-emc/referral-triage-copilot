using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.Api.Persistence;

public enum ReferralStatus
{
    New,
    Processing,
    AwaitingDecision,
    Decided,

    /// <summary>The model could not be reached. Triage can be started again.</summary>
    Failed,
}

/// <summary>A referral letter and its progress through triage.</summary>
public sealed class Referral
{
    public required string Id { get; init; }

    public required string PatientId { get; init; }

    public required string Subject { get; init; }

    public required string From { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public required string LetterText { get; init; }

    /// <summary>Text in the letter that a reader cannot see. Shown to the clinician, never given to the model.</summary>
    public string? HiddenText { get; init; }

    /// <summary>
    /// The letter hides text or seems to address an AI. Null only for letters saved before this was stored, until
    /// the next start screens them.
    /// </summary>
    public required bool? Suspicious { get; set; }

    public ReferralStatus Status { get; set; } = ReferralStatus.New;

    /// <summary>The decision, else the proposal, else an emergency found by the rules. Lets the inbox skip the review.</summary>
    public ProposalOutcome? Outcome { get; private set; }

    /// <summary>Goes with <see cref="Outcome"/>.</summary>
    public Urgency? Urgency { get; private set; }

    /// <summary>The workflow run that holds this referral's checkpoints.</summary>
    public string? SessionId { get; set; }

    public TriageReview? Review { get; private set; }

    public ClinicianDecision? Decision { get; private set; }

    public void SetReview(TriageReview? review)
    {
        Review = review;
        // Without a proposal, a red flag must still stand out in the inbox.
        (Outcome, Urgency) = review switch
        {
            { Proposal: { } proposal } => (proposal.Outcome, proposal.Urgency),
            { RedFlags.Count: > 0 } => (ProposalOutcome.Triage, Core.Domain.Urgency.Emergency),
            _ => ((ProposalOutcome?)null, (Urgency?)null),
        };
    }
}
