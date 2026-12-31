using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Extensions.AI;
using Triage.Core.Data;
using Triage.Core.Safety;
using Triage.Core.Workflow;

namespace Triage.Evals;

/// <summary>Runs cases through the same workflow as the app, one at a time to respect the free quota.</summary>
public sealed class EvalRunner(
    IChatClient model,
    IClinicalToolsProvider tools,
    SyntheticData data,
    EvalSet set,
    TimeSpan pause = default
)
{
    /// <summary>More failures in a row mean the service is refusing us, and going on would only waste quota.</summary>
    private const int MaxFailuresInARow = 2;

    /// <returns>The results so far. Fewer than the cases when the run stopped early.</returns>
    public async Task<IReadOnlyList<EvalResult>> RunAsync(
        IReadOnlyList<EvalCase> cases,
        Action<EvalResult> onResult,
        CancellationToken cancellationToken
    )
    {
        var results = new List<EvalResult>();
        var failures = 0;
        foreach (var item in cases)
        {
            var result = await RunAsync(item, cancellationToken);
            results.Add(result);
            onResult(result);

            failures = result.Error is null ? 0 : failures + 1;
            if (failures == MaxFailuresInARow)
            {
                break;
            }

            if (results.Count < cases.Count)
            {
                await Task.Delay(pause, cancellationToken);
            }
        }

        return results;
    }

    private async Task<EvalResult> RunAsync(EvalCase item, CancellationToken cancellationToken)
    {
        var letter = set.Letters[item.LetterId];
        var patient = data.Patients[letter.PatientId];
        try
        {
            var review = await new TriageWorkflow(
                model,
                tools,
                new DiscardedCheckpoints()
            ).StartAsync(
                new TriageRequest(
                    letter,
                    new PatientIdentity(patient.Id, patient.Name, patient.DateOfBirth)
                ),
                Guid.NewGuid().ToString("N"),
                cancellationToken
            );
            return EvalResult.Score(item, letter, review);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            return EvalResult.Failed(item, e);
        }
    }

    /// <summary>The evals stop where the clinician would decide, so nothing is ever resumed.</summary>
    private sealed class DiscardedCheckpoints : JsonCheckpointStore
    {
        public override ValueTask<CheckpointInfo> CreateCheckpointAsync(
            string sessionId,
            JsonElement value,
            CheckpointInfo? parent = null
        ) => ValueTask.FromResult(new CheckpointInfo(sessionId, Guid.NewGuid().ToString("N")));

        public override ValueTask<JsonElement> RetrieveCheckpointAsync(
            string sessionId,
            CheckpointInfo key
        ) => throw new NotSupportedException("Evals do not resume.");

        public override ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(
            string sessionId,
            CheckpointInfo? withParent = null
        ) => ValueTask.FromResult<IEnumerable<CheckpointInfo>>([]);
    }
}
