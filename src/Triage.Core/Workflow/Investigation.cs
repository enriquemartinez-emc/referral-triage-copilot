using Triage.Core.Domain;
using Triage.Core.Safety;

namespace Triage.Core.Workflow;

/// <summary>A text the model was given besides the letter: part of the patient record, or a guideline.</summary>
public sealed record Source(string Id, string Title, string Text);

/// <summary>One lookup the model asked for.</summary>
/// <param name="Query">What it searched for. Null for lookups without a search text.</param>
/// <param name="SourceIds">The sources it returned.</param>
public sealed record Lookup(
    string Title,
    string? Query,
    bool Succeeded,
    IReadOnlyList<string> SourceIds
)
{
    /// <summary>Null for lookups that were not run, or were saved before times were kept.</summary>
    public long? DurationMs { get; init; }
}

/// <param name="LimitReached">The model was stopped before it said it was done.</param>
public sealed record Investigation(
    IReadOnlyList<Lookup> Lookups,
    IReadOnlyList<Source> Sources,
    bool LimitReached
)
{
    public static Investigation Empty { get; } = new([], [], false);
}

/// <summary>Stops the agent from looping, stalling or using up the model quota.</summary>
public sealed record InvestigationLimits(int Turns, int Lookups, TimeSpan PerLookup, TimeSpan Total)
{
    /// <summary>The investigate prompt tells the model the first two numbers. Change both together.</summary>
    public static InvestigationLimits Default { get; } =
        new(3, 6, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(3));
}

/// <summary>A letter to triage, and whose it is. The identity is only used to mask it.</summary>
public sealed record TriageRequest(ReferralLetter Letter, PatientIdentity Patient)
{
    internal IdentifierMask CreateMask() => new(Patient, Letter.From);
}

/// <summary>The letter together with everything found for it.</summary>
/// <param name="Step">Null when there was no text to work on.</param>
internal sealed record InvestigatedLetter(
    TriageRequest Request,
    Investigation Investigation,
    TriageStep? Step
);

/// <summary>The letter together with the checked answer of the model.</summary>
internal sealed record ProposedLetter(ReferralLetter Letter, TriageReview Review);
