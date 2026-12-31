using Triage.Core.Workflow;

namespace Triage.Api.Persistence;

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
