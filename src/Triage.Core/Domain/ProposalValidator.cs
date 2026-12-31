namespace Triage.Core.Domain;

/// <summary>Checks a proposal in plain code, so an invalid one never reaches the clinician as a valid one.</summary>
public static class ProposalValidator
{
    /// <summary>Shorter quotes, such as a single common word, would match almost any source.</summary>
    private const int MinimumQuoteLength = 10;

    /// <param name="sources">Every text the model was given, by source ID.</param>
    /// <returns>The problems found. Empty when the proposal is valid.</returns>
    public static IReadOnlyList<string> Validate(
        TriageProposal proposal,
        IReadOnlyDictionary<string, string> sources
    )
    {
        var problems = new List<string>();

        switch (proposal.Outcome)
        {
            case ProposalOutcome.Triage when proposal.Urgency is null:
                problems.Add("A triage outcome needs an urgency.");
                break;
            case ProposalOutcome.Triage when !Enum.IsDefined(proposal.Urgency.Value):
                problems.Add("The urgency is not a known level.");
                break;
            case ProposalOutcome.Triage:
                break;
            case ProposalOutcome.NeedsInformation:
                if (proposal.Urgency is not null)
                {
                    problems.Add("A needs-information outcome must not have an urgency.");
                }

                if (!proposal.MissingInformation.Any(item => !string.IsNullOrWhiteSpace(item)))
                {
                    problems.Add("A needs-information outcome must say what is missing.");
                }

                break;
            default:
                problems.Add("The outcome is not a known value.");
                break;
        }

        if (string.IsNullOrWhiteSpace(proposal.Specialty))
        {
            problems.Add("The specialty is empty.");
        }

        if (string.IsNullOrWhiteSpace(proposal.Rationale))
        {
            problems.Add("The rationale is empty.");
        }

        if (proposal.Citations.Count == 0)
        {
            problems.Add("At least one citation is required.");
        }

        for (var i = 0; i < proposal.Citations.Count; i++)
        {
            if (CheckCitation(proposal.Citations[i], sources) is { } problem)
            {
                problems.Add($"Citation {i + 1} {problem}");
            }
        }

        return problems;
    }

    // Messages leave out the quote and source ID: both are model output and could carry patient data into logs.
    private static string? CheckCitation(
        Citation citation,
        IReadOnlyDictionary<string, string> sources
    )
    {
        if (!sources.TryGetValue(citation.SourceId, out var source))
        {
            return "refers to an unknown source.";
        }

        if (citation.Quote.Trim().Length < MinimumQuoteLength)
        {
            return "has a quote that is too short to verify.";
        }

        return QuoteFinder.Find(source, citation.Quote) is null
            ? "has a quote that is not in its source."
            : null;
    }
}
