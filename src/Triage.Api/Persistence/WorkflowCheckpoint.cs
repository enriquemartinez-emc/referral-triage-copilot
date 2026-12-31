namespace Triage.Api.Persistence;

/// <summary>Saved workflow state, so a run can wait for a clinician across restarts.</summary>
public sealed class WorkflowCheckpoint
{
    public long Id { get; init; }

    public required string SessionId { get; init; }

    public required string CheckpointId { get; init; }

    public string? ParentId { get; init; }

    public required string State { get; init; }
}
