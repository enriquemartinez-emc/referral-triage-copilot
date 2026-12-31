using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;

namespace Triage.Core.Workflow;

/// <summary>
/// Reads the saved pause but keeps new checkpoints in memory. The pause therefore stays the latest saved state,
/// and a decision that could not be stored can be made again. Use one instance per decision.
/// </summary>
internal sealed class PausedCheckpointStore(JsonCheckpointStore saved) : JsonCheckpointStore
{
    private readonly List<(CheckpointInfo Info, JsonElement Value)> _new = [];

    public override ValueTask<CheckpointInfo> CreateCheckpointAsync(
        string sessionId,
        JsonElement value,
        CheckpointInfo? parent = null
    )
    {
        var info = new CheckpointInfo(sessionId, Guid.NewGuid().ToString("N"));
        lock (_new)
        {
            _new.Add((info, value.Clone()));
        }

        return ValueTask.FromResult(info);
    }

    public override ValueTask<JsonElement> RetrieveCheckpointAsync(
        string sessionId,
        CheckpointInfo key
    )
    {
        lock (_new)
        {
            var index = _new.FindIndex(c => c.Info.CheckpointId == key.CheckpointId);
            if (index >= 0)
            {
                return ValueTask.FromResult(_new[index].Value);
            }
        }

        return saved.RetrieveCheckpointAsync(sessionId, key);
    }

    public override ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(
        string sessionId,
        CheckpointInfo? withParent = null
    ) => saved.RetrieveIndexAsync(sessionId, withParent);
}
