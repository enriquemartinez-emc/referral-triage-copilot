using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.EntityFrameworkCore;

namespace Triage.Api.Persistence;

public sealed class PostgresCheckpointStore(IServiceScopeFactory scopes) : JsonCheckpointStore
{
    public override async ValueTask<CheckpointInfo> CreateCheckpointAsync(
        string sessionId,
        JsonElement value,
        CheckpointInfo? parent = null
    )
    {
        var info = new CheckpointInfo(sessionId, Guid.NewGuid().ToString("N"));
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TriageDbContext>();
        db.Checkpoints.Add(
            new WorkflowCheckpoint
            {
                SessionId = sessionId,
                CheckpointId = info.CheckpointId,
                ParentId = parent?.CheckpointId,
                State = value.GetRawText(),
            }
        );
        await db.SaveChangesAsync();

        return info;
    }

    public override async ValueTask<JsonElement> RetrieveCheckpointAsync(
        string sessionId,
        CheckpointInfo key
    )
    {
        await using var scope = scopes.CreateAsyncScope();
        var state = await scope
            .ServiceProvider.GetRequiredService<TriageDbContext>()
            .Checkpoints.Where(c => c.SessionId == sessionId && c.CheckpointId == key.CheckpointId)
            .Select(c => c.State)
            .SingleAsync();

        return JsonElement.Parse(state);
    }

    /// <summary>Oldest first, because the framework treats the last entry as the latest.</summary>
    public override async ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(
        string sessionId,
        CheckpointInfo? withParent = null
    )
    {
        await using var scope = scopes.CreateAsyncScope();
        var query = scope
            .ServiceProvider.GetRequiredService<TriageDbContext>()
            .Checkpoints.Where(c => c.SessionId == sessionId);
        if (withParent is not null)
        {
            query = query.Where(c => c.ParentId == withParent.CheckpointId);
        }

        var ids = await query.OrderBy(c => c.Id).Select(c => c.CheckpointId).ToListAsync();
        return ids.Select(id => new CheckpointInfo(sessionId, id));
    }
}
