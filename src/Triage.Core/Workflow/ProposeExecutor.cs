using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;

namespace Triage.Core.Workflow;

/// <summary>Asks the model for a proposal and checks it. An invalid answer gets one more try, then becomes a manual review.</summary>
internal sealed class ProposeExecutor(IChatClient chatClient)
    : Executor<InvestigatedLetter, ProposedLetter>("propose")
{
    private const int MaxAttempts = 2;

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

    public override async ValueTask<ProposedLetter> HandleAsync(
        InvestigatedLetter message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default
    )
    {
        var (request, investigation, lookUp) = message;
        var letter = request.Letter;
        if (string.IsNullOrWhiteSpace(letter.Text))
        {
            return Result(null, ["The letter has no readable text. It may be a scanned image."]);
        }

        var meter = new StepMeter(TriageStepKind.Propose);

        // Exactly the texts the model was given, so a quote cannot come from anywhere else.
        var mask = request.CreateMask();
        var masked = investigation.Sources.ToDictionary(s => s.Id, s => mask.Apply(s.Text));
        masked[Citation.LetterSource] = mask.Apply(letter.Text);
        var sources = masked.ToDictionary(m => m.Key, m => m.Value.Text);

        List<ChatMessage> messages =
        [
            new(ChatRole.System, Prompt),
            new(ChatRole.User, Describe(sources, investigation)),
        ];
        IReadOnlyList<string> problems = [];
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var response = await chatClient.GetResponseAsync(
                [.. messages],
                RequestOptions.Clone(),
                cancellationToken
            );
            meter.Add(response);
            var proposal = Parse(response.Text);
            problems = proposal is null
                ? ["The model's answer could not be read."]
                : ProposalValidator.Validate(proposal, sources);
            if (proposal is not null && problems.Count == 0)
            {
                // The clinician reads quotes in the original words.
                return Result(
                    proposal with
                    {
                        Citations =
                        [
                            .. proposal.Citations.Select(c =>
                                c with
                                {
                                    Quote = masked[c.SourceId].Restore(c.Quote)!,
                                }
                            ),
                        ],
                    },
                    problems,
                    meter.Finish()
                );
            }

            TriageMetrics.RejectedAnswers.Add(1);
            messages.Add(new ChatMessage(ChatRole.Assistant, response.Text));
            messages.Add(
                new ChatMessage(
                    ChatRole.User,
                    $"That answer was rejected:\n- {string.Join("\n- ", problems)}\nAnswer again, following every rule."
                )
            );
        }

        return Result(null, problems, meter.Finish());

        ProposedLetter Result(
            TriageProposal? accepted,
            IReadOnlyList<string> found,
            TriageStep? step = null
        ) =>
            new(
                letter,
                new TriageReview(accepted, found)
                {
                    Investigation = investigation,
                    Steps = [.. new[] { lookUp, step }.OfType<TriageStep>()],
                }
            );
    }

    private static string Describe(Dictionary<string, string> sources, Investigation investigation)
    {
        var parts = new List<string> { $"<letter>\n{sources[Citation.LetterSource]}\n</letter>" };
        parts.AddRange(
            investigation.Sources.Select(s => $"<source id=\"{s.Id}\">\n{sources[s.Id]}\n</source>")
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
