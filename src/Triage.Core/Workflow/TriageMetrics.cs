using System.Diagnostics.Metrics;

namespace Triage.Core.Workflow;

/// <summary>Counts that show how the model is doing. They never carry letter text or model output.</summary>
public static class TriageMetrics
{
    private static readonly Meter Meter = new("Triage.Workflow");

    /// <summary>Tagged with <c>raised</c>: whether a red-flag rule raised the urgency.</summary>
    public static Counter<long> Proposals { get; } =
        Meter.CreateCounter<long>(
            "triage.proposals",
            description: "Proposals shown to a clinician"
        );

    public static Counter<long> RejectedAnswers { get; } =
        Meter.CreateCounter<long>(
            "triage.answers.rejected",
            description: "Model answers that failed the checks, including first attempts"
        );

    public static Counter<long> Failures { get; } =
        Meter.CreateCounter<long>("triage.failures", description: "Triage runs that failed");

    /// <summary>Tagged with <c>kind</c>: approved, overridden, or without_proposal.</summary>
    public static Counter<long> Decisions { get; } =
        Meter.CreateCounter<long>("triage.decisions", description: "Decisions by clinicians");
}
