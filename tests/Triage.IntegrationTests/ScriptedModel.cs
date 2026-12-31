using System.Text.Json;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;

namespace Triage.IntegrationTests;

/// <summary>Fixed test answers, never presented as real model output. Looks two things up, then proposes.</summary>
/// <param name="quote">Text from the letter to cite, or null to fail.</param>
internal sealed class ScriptedModel(string? quote) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        if (quote is null)
        {
            throw new HttpRequestException("The model is down.");
        }

        if (options?.Tools is not null)
        {
            // One turn of lookups, then done.
            AIContent[] contents = messages.Any(m => m.Role == ChatRole.Tool)
                ? [new TextContent("Done")]
                :
                [
                    new FunctionCallContent("1", "get_patient_summary"),
                    new FunctionCallContent(
                        "2",
                        "search_guidelines",
                        new Dictionary<string, object?> { ["query"] = "chest pain" }
                    ),
                ];
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, contents)));
        }

        var proposal = new TriageProposal(
            ProposalOutcome.Triage,
            Urgency.Emergency,
            "Cardiology",
            "Scripted.",
            [],
            [new Citation("letter", quote), new Citation("patient_summary", "Year of birth:")]
        );
        var json = JsonSerializer.Serialize(proposal, JsonSerializerOptions.Web);
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, json)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
