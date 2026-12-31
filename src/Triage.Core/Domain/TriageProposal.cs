using System.Text.Json.Serialization;

namespace Triage.Core.Domain;

[JsonConverter(typeof(JsonStringEnumConverter<ProposalOutcome>))]
public enum ProposalOutcome
{
    /// <summary>The letter and record contain enough to propose an urgency.</summary>
    Triage,

    /// <summary>Urgency cannot be judged safely without more information.</summary>
    NeedsInformation,
}

/// <summary>
/// What the model proposes. It is untrusted until <see cref="ProposalValidator"/> accepts it,
/// and never final until a clinician decides.
/// </summary>
/// <param name="Urgency">Set only when the outcome is <see cref="ProposalOutcome.Triage"/>.</param>
public sealed record TriageProposal(
    ProposalOutcome Outcome,
    Urgency? Urgency,
    string Specialty,
    string Rationale,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<Citation> Citations
);

/// <param name="SourceId">The letter, record or guideline the quote comes from.</param>
/// <param name="Quote">Text copied word for word from that source.</param>
public sealed record Citation(string SourceId, string Quote)
{
    public const string LetterSource = "letter";
}
