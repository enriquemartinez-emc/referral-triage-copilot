using Microsoft.Extensions.AI;

namespace Triage.UnitTests;

internal sealed class StubChatClient(Func<ChatOptions?, ChatResponse> respond) : IChatClient
{
    public StubChatClient(Func<ChatResponse> respond)
        : this(_ => respond()) { }

    /// <summary>The messages of each request.</summary>
    public List<List<ChatMessage>> Requests { get; } = [];

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        Requests.Add([.. messages]);
        return Task.FromResult(respond(options));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
