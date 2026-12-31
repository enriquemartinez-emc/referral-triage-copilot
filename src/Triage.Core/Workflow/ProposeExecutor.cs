using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;

namespace Triage.Core.Workflow;

/// <summary>Asks the model for a proposal and checks it. An invalid answer becomes a manual review.</summary>
internal sealed class ProposeExecutor(IChatClient chatClient)
    : Executor<ReferralLetter, TriageReview>("propose")
{
    private const string LetterSource = "letter";

    private static readonly string Prompt = ReadPrompt("propose.v1");

    private static readonly ChatOptions RequestOptions = new()
    {
        Temperature = 0,
        MaxOutputTokens = 3000,
        ResponseFormat = ChatResponseFormat.ForJsonSchema<TriageProposal>(
            JsonSerializerOptions.Web
        ),
        AdditionalProperties = new() { ["strict"] = true },
    };

    public override async ValueTask<TriageReview> HandleAsync(
        ReferralLetter message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(message.Text))
        {
            return new TriageReview(
                null,
                ["The letter has no readable text. It may be a scanned image."]
            );
        }

        var response = await chatClient.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, Prompt),
                new ChatMessage(ChatRole.User, $"<letter>\n{message.Text}\n</letter>"),
            ],
            RequestOptions.Clone(),
            cancellationToken
        );

        if (Parse(response.Text) is not { } proposal)
        {
            return new TriageReview(null, ["The model's answer could not be read."]);
        }

        var problems = ProposalValidator.Validate(
            proposal,
            new Dictionary<string, string> { [LetterSource] = message.Text }
        );

        return new TriageReview(problems.Count == 0 ? proposal : null, problems);
    }

    private static TriageProposal? Parse(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<TriageProposal>(text, StrictJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions StrictJson = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static string ReadPrompt(string name)
    {
        using var stream = typeof(ProposeExecutor).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Prompt {name} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
