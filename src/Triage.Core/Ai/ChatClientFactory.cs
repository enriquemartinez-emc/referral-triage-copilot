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

    /// <summary>Any OpenAI-compatible service. Defaults to Groq.</summary>
    public Uri Endpoint { get; set; } = new("https://api.groq.com/openai/v1");

    /// <summary>Low by default, because the free quota is small.</summary>
    public int MaxRetries { get; set; } = 1;

    /// <summary>When set, real responses are also saved here for replay.</summary>
    public string? RecordTo { get; set; }
}

public static class ChatClientFactory
{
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
                Endpoint = options.Endpoint,
                NetworkTimeout = TimeSpan.FromSeconds(60),
                RetryPolicy = new ClientRetryPolicy(options.MaxRetries),
            }
        ).GetChatClient(options.Model).AsIChatClient();

        return options.RecordTo is { Length: > 0 } directory
            ? new RecordingChatClient(groq, directory)
            : groq;
    }
}
