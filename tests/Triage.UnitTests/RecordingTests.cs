using Microsoft.Extensions.AI;
using Triage.Core.Ai;

namespace Triage.UnitTests;

public sealed class RecordingTests : IDisposable
{
    private static readonly ChatMessage[] Messages = [new(ChatRole.User, "Hello")];

    private readonly string _directory = Directory.CreateTempSubdirectory("recordings").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task A_recorded_response_is_replayed_with_its_tool_calls_and_usage()
    {
        var original = new ChatResponse(
            new ChatMessage(
                ChatRole.Assistant,
                [
                    new TextContent("Hi"),
                    new FunctionCallContent(
                        "1",
                        "lookup",
                        new Dictionary<string, object?> { ["q"] = "x" }
                    ),
                ]
            )
        )
        {
            ModelId = "test-model",
            Usage = new UsageDetails { InputTokenCount = 3 },
        };
        using var recorder = new RecordingChatClient(new StubChatClient(original), _directory);
        await recorder.GetResponseAsync(Messages, cancellationToken: Token);

        using var replay = new ReplayChatClient(_directory);
        var replayed = await replay.GetResponseAsync(Messages, cancellationToken: Token);

        Assert.Equal("Hi", replayed.Text);
        Assert.Equal("test-model", replayed.ModelId);
        Assert.Equal(3, replayed.Usage?.InputTokenCount);
        Assert.Equal(
            "lookup",
            Assert.Single(replayed.Messages[0].Contents.OfType<FunctionCallContent>()).Name
        );
    }

    [Fact]
    public async Task A_missing_recording_fails_without_repeating_the_prompt()
    {
        using var replay = new ReplayChatClient(_directory);

        var error = await Assert.ThrowsAsync<MissingRecordingException>(() =>
            replay.GetResponseAsync(Messages, cancellationToken: Token)
        );

        Assert.Contains(Recording.Hash(Messages, null), error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Hello", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_hash_is_stable_and_changes_with_anything_that_shapes_the_answer()
    {
        var hash = Recording.Hash(Messages, null);

        Assert.Equal(hash, Recording.Hash([new ChatMessage(ChatRole.User, "Hello")], null));
        Assert.NotEqual(hash, Recording.Hash([new ChatMessage(ChatRole.User, "Hello!")], null));
        Assert.NotEqual(hash, Recording.Hash([new ChatMessage(ChatRole.System, "Hello")], null));
        Assert.NotEqual(hash, Recording.Hash(Messages, new ChatOptions { Temperature = 0.5f }));
        Assert.NotEqual(
            hash,
            Recording.Hash(Messages, new ChatOptions { ResponseFormat = ChatResponseFormat.Json })
        );
    }

    [Fact]
    public void Groq_without_a_key_fails_with_a_clear_message()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ChatClientFactory.Create(new AiOptions { Provider = AiProvider.Groq }, null, _directory)
        );

        Assert.Contains("Groq:ApiKey", error.Message, StringComparison.Ordinal);
    }

    private sealed class StubChatClient(ChatResponse response) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(response);

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
