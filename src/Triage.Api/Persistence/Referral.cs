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

    public ReferralStatus Status { get; set; } = ReferralStatus.New;

    /// <summary>The workflow run that holds this referral's checkpoints.</summary>
    public string? SessionId { get; set; }

    public TriageReview? Review { get; set; }

    public ClinicianDecision? Decision { get; set; }
}

/// <summary>The PDF a letter was read from. Kept apart from the referral so lists do not load it.</summary>
public sealed class LetterPdf
{
    public required string ReferralId { get; init; }

    public required byte[] Content { get; init; }

    public required IReadOnlyList<LetterWord> Words { get; init; }
}

/// <summary>One step in a referral's history. Holds no letter text or model output.</summary>
public sealed class TriageEvent
{
    public long Id { get; init; }

    public required string ReferralId { get; init; }

    public required ReferralStatus Status { get; init; }

    public required DateTimeOffset At { get; init; }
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
