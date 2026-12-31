using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;

namespace Triage.Core.Workflow;

/// <summary>Asks the model for a proposal and checks it. An invalid answer becomes a manual review.</summary>
internal sealed class ProposeExecutor(IChatClient chatClient)
    : Executor<InvestigatedLetter, TriageReview>("propose")
{
    private static readonly string Prompt = PromptFile.Read("propose.v2");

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
        InvestigatedLetter message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default
    )
    {
        var (letter, investigation) = message;
        if (string.IsNullOrWhiteSpace(letter.Text))
        {
            return new TriageReview(
                null,
                ["The letter has no readable text. It may be a scanned image."]
            );
        }

        var response = await chatClient.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, Prompt),
                new ChatMessage(ChatRole.User, Describe(letter, investigation)),
            ],
            RequestOptions.Clone(),
            cancellationToken
        );

        if (Parse(response.Text) is not { } proposal)
        {
            return Review(null, ["The model's answer could not be read."]);
        }

        // Exactly the texts the model was given, so a quote cannot come from anywhere else.
        var sources = investigation.Sources.ToDictionary(s => s.Id, s => s.Text);
        sources[Citation.LetterSource] = letter.Text;
        var problems = ProposalValidator.Validate(proposal, sources);

        return Review(problems.Count == 0 ? proposal : null, problems);

        TriageReview Review(TriageProposal? accepted, IReadOnlyList<string> found) =>
            new(accepted, found) { Investigation = investigation };
    }

    private static string Describe(ReferralLetter letter, Investigation investigation)
    {
        var parts = new List<string> { $"<letter>\n{letter.Text}\n</letter>" };
        parts.AddRange(
            investigation.Sources.Select(s => $"<source id=\"{s.Id}\">\n{s.Text}\n</source>")
        );

        var failed = investigation.Lookups.Where(l => !l.Succeeded).Select(l => l.Title).Distinct();
        if (string.Join(", ", failed) is { Length: > 0 } titles)
        {
            parts.Add($"Failed lookups: {titles}");
        }

        return string.Join("\n\n", parts);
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
}
