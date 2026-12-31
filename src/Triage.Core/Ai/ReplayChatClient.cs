using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Triage.Core.Ai;

public sealed class MissingRecordingException(string requestHash)
    : InvalidOperationException(
        $"No recorded model response for request {requestHash}. Replay mode only covers requests that were "
            + "recorded before. If a prompt changed, record it again with the Groq provider."
    );

/// <summary>Answers from recorded responses. Needs no key or network, and never makes up an answer.</summary>
public sealed class ReplayChatClient : IChatClient
{
    private readonly Dictionary<string, Recording> _recordings;

    public ReplayChatClient(string directory)
    {
        _recordings = Directory.Exists(directory)
            ? Directory
                .EnumerateFiles(directory, "*.json")
                .Select(Read)
                .ToDictionary(r => r.RequestHash)
            : [];
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var hash = Recording.Hash(messages, options);

        return _recordings.TryGetValue(hash, out var recording)
            ? Task.FromResult(recording.Response)
            : Task.FromException<ChatResponse>(new MissingRecordingException(hash));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException("Streaming is not recorded.");

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    internal static Recording Read(string path) =>
        JsonSerializer.Deserialize<Recording>(File.ReadAllText(path), Recording.Json)
        ?? throw new InvalidDataException($"{path} is empty.");
}
