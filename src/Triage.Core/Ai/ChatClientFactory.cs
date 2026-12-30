using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Triage.Core.Ai;

public enum AiProvider
{
    Replay,
    Groq,
}

public sealed class AiOptions
{
    public AiProvider Provider { get; set; } = AiProvider.Replay;

    public string Model { get; set; } = "openai/gpt-oss-120b";

    /// <summary>When set, real responses are also saved here for replay.</summary>
    public string? RecordTo { get; set; }
}

public static class ChatClientFactory
{
    private static readonly Uri GroqEndpoint = new("https://api.groq.com/openai/v1");

    public static IChatClient Create(
        AiOptions options,
        string? groqApiKey,
        string recordingsDirectory
    )
    {
        var client = options.Provider switch
        {
            AiProvider.Replay => new ReplayChatClient(recordingsDirectory),
            AiProvider.Groq => CreateGroq(options, groqApiKey),
            _ => throw new InvalidOperationException($"Unknown AI provider {options.Provider}."),
        };

        // Letters and answers must never reach telemetry, whatever the environment says.
        return client
            .AsBuilder()
            .UseOpenTelemetry(sourceName: "Triage.Ai", configure: ai =>
                ai.EnableSensitiveData = false
            )
            .Build();
    }

    private static IChatClient CreateGroq(AiOptions options, string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "The Groq provider needs the setting Groq:ApiKey. See the README, or use the Replay provider."
            );
        }

        var groq = new OpenAIClient(
            new ApiKeyCredential(apiKey),
            new OpenAIClientOptions
            {
                Endpoint = GroqEndpoint,
                NetworkTimeout = TimeSpan.FromSeconds(60),
                // One retry only: the free quota is small.
                RetryPolicy = new ClientRetryPolicy(maxRetries: 1),
            }
        ).GetChatClient(options.Model).AsIChatClient();

        return options.RecordTo is { Length: > 0 } directory
            ? new RecordingChatClient(groq, directory)
            : groq;
    }
}
