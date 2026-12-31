using System.Diagnostics;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using Triage.Core.Ai;

namespace Triage.Core.Workflow;

[JsonConverter(typeof(JsonStringEnumConverter<TriageStepKind>))]
public enum TriageStepKind
{
    LookUp,
    Propose,
    Check,
}

/// <summary>What one step of the workflow cost.</summary>
/// <param name="Tokens">Null when the provider did not report them for every call.</param>
/// <param name="Replayed">At least one answer came from a recording, so the time is not the model's.</param>
public sealed record TriageStep(
    TriageStepKind Kind,
    long DurationMs,
    int ModelCalls,
    long? Tokens,
    bool Replayed
);

/// <summary>Measures one step, from its creation until <see cref="Finish"/>.</summary>
internal sealed class StepMeter(TriageStepKind kind)
{
    private readonly long _started = Stopwatch.GetTimestamp();
    private int _modelCalls;
    private long? _tokens = 0;
    private bool _replayed;

    public void Add(ChatResponse response)
    {
        _modelCalls++;
        // Adding an unknown count makes the total unknown, instead of too low.
        _tokens += response.Usage?.TotalTokenCount;
        _replayed |= Recording.IsReplayed(response);
    }

    public TriageStep Finish() =>
        new(
            kind,
            (long)Stopwatch.GetElapsedTime(_started).TotalMilliseconds,
            _modelCalls,
            _tokens,
            _replayed
        );
}
