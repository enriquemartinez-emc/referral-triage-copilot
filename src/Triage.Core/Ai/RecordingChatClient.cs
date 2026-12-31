using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Triage.Core.Ai;

/// <summary>Saves each response from a real model so <see cref="ReplayChatClient"/> can return it later.</summary>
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
        var response = await base.GetResponseAsync(request, options, cancellationToken);

        var recording = new Recording(
            Recording.Hash(request, options),
            DateTimeOffset.UtcNow,
            response
        );
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(
            Path.Combine(directory, $"{recording.RequestHash}.json"),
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
