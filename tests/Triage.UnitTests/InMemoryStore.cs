using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;

namespace Triage.UnitTests;

internal sealed class InMemoryStore : JsonCheckpointStore
{
    private readonly List<(CheckpointInfo Info, JsonElement Value)> _items = [];

    public override ValueTask<CheckpointInfo> CreateCheckpointAsync(
        string sessionId,
        JsonElement value,
        CheckpointInfo? parent = null
    )
    {
        var info = new CheckpointInfo(sessionId, Guid.NewGuid().ToString("N"));
        _items.Add((info, value.Clone()));
        return ValueTask.FromResult(info);
    }

    public override ValueTask<JsonElement> RetrieveCheckpointAsync(
        string sessionId,
        CheckpointInfo key
    ) => ValueTask.FromResult(_items.Single(i => i.Info.CheckpointId == key.CheckpointId).Value);

    public override ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(
        string sessionId,
        CheckpointInfo? withParent = null
    ) => ValueTask.FromResult(_items.Where(i => i.Info.SessionId == sessionId).Select(i => i.Info));
}
