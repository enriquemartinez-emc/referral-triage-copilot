using System.Text.RegularExpressions;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;
using Triage.Core.Safety;

namespace Triage.Core.Workflow;

/// <summary>
/// Lets the model choose what to look up before anything is proposed. Separate from the proposal, because the
/// hosted model cannot combine tools with a fixed answer format.
/// </summary>
internal sealed partial class InvestigateExecutor(
    IChatClient chatClient,
    IClinicalToolsProvider provider,
    InvestigationLimits limits
) : Executor<TriageRequest, InvestigatedLetter>("investigate")
{
    public const string MedicinesTool = "get_medications";
    public const string MedicinesSource = "medications";

    private const string GuidelineSearch = "search_guidelines";

    /// <summary>
    /// The only tools the model may use, so a tool added to the server is not offered to it by accident.
    /// </summary>
    private static readonly Dictionary<string, (string SourceId, string Title)> Allowed = new()
    {
        [MedicinesTool] = (MedicinesSource, "Medicines"),
        ["get_patient_summary"] = ("patient_summary", "Patient summary"),
        ["get_recent_results"] = ("recent_results", "Test results"),
        [GuidelineSearch] = ("", "Guideline search"),
    };

    private static readonly string Prompt = PromptFile.Read("investigate.v1");

    public override async ValueTask<InvestigatedLetter> HandleAsync(
        TriageRequest message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(message.Letter.Text))
        {
            return new InvestigatedLetter(message, Investigation.Empty);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limits.Total);
        try
        {
            return new InvestigatedLetter(message, await InvestigateAsync(message, timeout.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The investigation took too long.");
        }
    }

    private async Task<Investigation> InvestigateAsync(
        TriageRequest request,
        CancellationToken cancellationToken
    )
    {
        var letter = request.Letter;
        var mask = request.CreateMask();
        await using var clinical = await provider.OpenAsync(letter.PatientId, cancellationToken);
        var options = new ChatOptions
        {
            Temperature = 0,
            MaxOutputTokens = 1500,
            // A fixed order, because recordings are found by the exact request.
            Tools =
            [
                .. clinical
                    .Tools.Where(t => Allowed.ContainsKey(t.Name))
                    .OrderBy(t => t.Name, StringComparer.Ordinal),
            ],
        };
        List<ChatMessage> messages =
        [
            new(ChatRole.System, Prompt),
            new(ChatRole.User, $"<letter>\n{mask.Apply(letter.Text).Text}\n</letter>"),
        ];
        var lookups = new List<Lookup>();
        var sources = new List<Source>();

        for (var turn = 0; turn < limits.Turns; turn++)
        {
            var response = await chatClient.GetResponseAsync(
                [.. messages],
                options.Clone(),
                cancellationToken
            );
            var calls = response
                .Messages.SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .ToList();
            if (calls.Count == 0)
            {
                return new Investigation(lookups, sources, LimitReached: false);
            }

            var allowed = calls.Take(limits.Lookups - lookups.Count).ToList();
            var results = new List<AIContent>();
            foreach (var call in allowed)
            {
                var (lookup, found, text) = await RunAsync(clinical, call, mask, cancellationToken);
                lookups.Add(lookup);
                sources.AddRange(found.Where(f => sources.TrueForAll(s => s.Id != f.Id)));
                results.Add(new FunctionResultContent(call.CallId, mask.Apply(text).Text));
            }

            if (lookups.Count >= limits.Lookups)
            {
                break;
            }

            // Only the calls: provider extras in the original message would not survive being recorded.
            messages.Add(
                new ChatMessage(
                    ChatRole.Assistant,
                    [.. allowed.Select(c => new FunctionCallContent(c.CallId, c.Name, c.Arguments))]
                )
            );
            messages.Add(new ChatMessage(ChatRole.Tool, results));
        }

        return new Investigation(lookups, sources, LimitReached: true);
    }

    private async Task<(Lookup Lookup, IReadOnlyList<Source> Found, string Text)> RunAsync(
        IClinicalTools clinical,
        FunctionCallContent call,
        IdentifierMask mask,
        CancellationToken cancellationToken
    )
    {
        if (!Allowed.TryGetValue(call.Name, out var tool))
        {
            return (
                new Lookup("Unknown lookup", null, false, []),
                [],
                "There is no lookup with that name."
            );
        }

        var arguments = new Dictionary<string, object?>(
            call.Arguments ?? new Dictionary<string, object?>()
        );
        var query =
            call.Name == GuidelineSearch && arguments.TryGetValue("query", out var value)
                ? mask.Apply(value?.ToString() ?? "").Text
                : null;
        if (query is not null)
        {
            arguments["query"] = query;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limits.PerLookup);
        try
        {
            var text = await clinical.CallAsync(call.Name, arguments, timeout.Token);
            IReadOnlyList<Source> found =
                call.Name == GuidelineSearch
                    ? ReadGuidelines(text)
                    : [new Source(tool.SourceId, tool.Title, text)];
            return (new Lookup(tool.Title, query, true, [.. found.Select(f => f.Id)]), found, text);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The clinician sees which lookup failed, and the model is told not to guess its result.
            return (new Lookup(tool.Title, query, false, []), [], "The lookup failed.");
        }
    }

    /// <summary>Splits a search result, so that each guideline can be cited and checked on its own.</summary>
    private static List<Source> ReadGuidelines(string text) =>
        [
            .. GuidelineBlock()
                .Matches(text)
                .Select(m => new Source(
                    m.Groups["id"].Value,
                    $"Guideline: {m.Groups["text"].Value.Split('\n')[0].TrimStart('#').Trim()}",
                    m.Groups["text"].Value
                )),
        ];

    [GeneratedRegex(
        """<guideline id="(?<id>[^"]+)">\n(?<text>.*?)\n</guideline>""",
        RegexOptions.Singleline | RegexOptions.ExplicitCapture
    )]
    private static partial Regex GuidelineBlock();
}
