using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Triage.Core.Workflow;

namespace Triage.IntegrationTests;

/// <summary>Collects triage metrics. Tests that run at the same time are included, so only check for presence.</summary>
internal sealed class MetricLog : IDisposable
{
    private readonly MeterListener _listener = new();

    public MetricLog()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter == TriageMetrics.Decisions.Meter)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>(
            (instrument, _, tags, _) =>
                Seen.Add($"{instrument.Name} {(tags.IsEmpty ? "" : tags[0].Value)}".Trim())
        );
        _listener.Start();
    }

    public ConcurrentBag<string> Seen { get; } = [];

    public void Dispose() => _listener.Dispose();
}
