using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Triage.Core.Ai;

/// <summary>A real model response, saved so it can be replayed without a key.</summary>
public sealed record Recording(string RequestHash, DateTimeOffset RecordedAt, ChatResponse Response)
{
    private const string ReplayedKey = "triage.replayed";

    public static JsonSerializerOptions Json { get; } =
        new(AIJsonUtilities.DefaultOptions) { WriteIndented = true };

    /// <summary>Whether this answer was read from a file instead of coming from the model just now.</summary>
    public static bool IsReplayed(ChatResponse response) =>
        response.AdditionalProperties?.ContainsKey(ReplayedKey) == true;

    internal static Recording Read(string path)
    {
        var recording = JsonSerializer.Deserialize<Recording>(File.ReadAllText(path), Json)
            ?? throw new InvalidDataException($"{path} is empty.");
        (recording.Response.AdditionalProperties ??= [])[ReplayedKey] = true;
        return recording;
    }

    /// <summary>
    /// Identifies a request by everything that shapes the answer: messages, output format, tools and
    /// temperature. Any prompt change gives a new hash, so a stale recording can never be replayed.
    /// </summary>
    public static string Hash(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        var request = new
        {
            Instructions = options?.Instructions,
            Messages = messages.Select(m => new { Role = m.Role.Value, m.Contents }),
            Format = options?.ResponseFormat,
            Tools = options?.Tools?.Select(t => new
            {
                t.Name,
                t.Description,
                Schema = (t as AIFunctionDeclaration)?.JsonSchema,
            }),
            options?.Temperature,
        };
        var json = JsonSerializer.Serialize(request, AIJsonUtilities.DefaultOptions);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }
}
