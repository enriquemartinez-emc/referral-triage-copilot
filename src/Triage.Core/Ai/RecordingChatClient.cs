using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Triage.Core.Ai;

/// <summary>
/// Saves each response from a real model so <see cref="ReplayChatClient"/> can return it later. A request that was
/// already recorded is answered from its file, so an interrupted run can continue without using more quota.
/// </summary>
public sealed class RecordingChatClient(IChatClient inner, string directory)
    : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var request = messages.ToList();
        var hash = Recording.Hash(request, options);
        var path = Path.Combine(directory, $"{hash}.json");
        if (File.Exists(path))
        {
            return ReplayChatClient.Read(path).Response;
        }

        var response = await base.GetResponseAsync(request, options, cancellationToken);

        var recording = new Recording(hash, DateTimeOffset.UtcNow, response);
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(
            path,
            JsonSerializer.Serialize(recording, Recording.Json) + "\n",
            cancellationToken
        );

        return response;
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException("Streaming is not recorded.");
}
