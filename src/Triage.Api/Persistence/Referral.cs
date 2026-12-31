using Triage.Core.Domain;
using Triage.Core.Letters;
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

/// <summary>The PDF a letter was read from. Kept apart from the referral so lists do not load it.</summary>
public sealed class LetterPdf
{
    public required string ReferralId { get; init; }

    public required byte[] Content { get; init; }

    public required IReadOnlyList<LetterWord> Words { get; init; }
}

/// <summary>
/// One step in a referral's history, with a copy of what was known at that moment. The database refuses to change
/// or delete these rows.
/// </summary>
public sealed class TriageEvent
{
    public long Id { get; init; }

    public required string ReferralId { get; init; }

    public required ReferralStatus Status { get; init; }

    public required DateTimeOffset At { get; init; }

    /// <summary>What the clinician was shown. Set when a proposal is ready.</summary>
    public TriageReview? Review { get; init; }

    /// <summary>Set when a clinician has decided.</summary>
    public ClinicianDecision? Decision { get; init; }

    /// <summary>The provider and model that were asked. Set when triage has run.</summary>
    public string? Model { get; init; }

    /// <summary>The kind of error, without its message, which can repeat parts of the letter.</summary>
    public string? Error { get; init; }
}

/// <summary>Saved workflow state, so a run can wait for a clinician across restarts.</summary>
public sealed class WorkflowCheckpoint
{
    public long Id { get; init; }

    public required string SessionId { get; init; }

    public required string CheckpointId { get; init; }

    public string? ParentId { get; init; }

    public required string State { get; init; }
}
