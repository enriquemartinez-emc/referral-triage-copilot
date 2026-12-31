using Triage.Api.Persistence;
using Triage.Core.Domain;
using Triage.Core.Letters;
using Triage.Core.Workflow;

namespace Triage.Api.Referrals;

// What the API promises its callers. Kept apart from the workflow's own types, so those can change freely.

/// <param name="Total">The number of referrals on all pages.</param>
public sealed record ReferralPage(IReadOnlyList<ReferralSummary> Items, int Total);

/// <param name="Suspicious">The letter hides text or seems to address an AI.</param>
/// <param name="Outcome">The clinician's decision. Before that, the proposal, or an emergency found by the red-flag rules.</param>
public sealed record ReferralSummary(
    string Id,
    string PatientId,
    string PatientName,
    string Subject,
    string From,
    DateTimeOffset ReceivedAt,
    ReferralStatus Status,
    bool Suspicious,
    ProposalOutcome? Outcome,
    Urgency? Urgency
);

public sealed record ReferralDetail(
    ReferralSummary Summary,
    string LetterText,
    bool HasPdf,
    string? HiddenText,
    IReadOnlyList<string> Instructions,
    ReviewResponse? Review,
    IReadOnlyList<LocatedCitation> Citations,
    DecisionResponse? Decision
);

/// <param name="Proposal">Null when the model's answer was rejected.</param>
/// <param name="RaisedFrom">What the model proposed, when a red flag raised it.</param>
public sealed record ReviewResponse(
    ProposalResponse? Proposal,
    IReadOnlyList<string> Problems,
    IReadOnlyList<RedFlagResponse> RedFlags,
    LevelResponse? RaisedFrom,
    IReadOnlyList<StepResponse> Steps,
    InvestigationResponse Investigation
)
{
    public static ReviewResponse From(TriageReview review) =>
        new(
            review.Proposal is { } p
                ? new ProposalResponse(
                    p.Outcome,
                    p.Urgency,
                    p.Specialty,
                    p.Rationale,
                    p.MissingInformation
                )
                : null,
            review.Problems,
            [.. review.RedFlags.Select(f => new RedFlagResponse(f.Guideline, f.Rule, f.Evidence))],
            LevelResponse.From(review.RaisedFrom),
            [
                .. review.Steps.Select(s => new StepResponse(
                    s.Kind,
                    s.DurationMs,
                    s.ModelCalls,
                    s.Tokens,
                    s.Replayed
                )),
            ],
            new InvestigationResponse(
                [
                    .. review.Investigation.Lookups.Select(l => new LookupResponse(
                        l.Title,
                        l.Query,
                        l.Succeeded,
                        l.SourceIds,
                        l.DurationMs
                    )),
                ],
                [
                    .. review.Investigation.Sources.Select(s => new SourceResponse(
                        s.Id,
                        s.Title,
                        s.Text
                    )),
                ],
                review.Investigation.LimitReached
            )
        );
}

public sealed record ProposalResponse(
    ProposalOutcome Outcome,
    Urgency? Urgency,
    string Specialty,
    string Rationale,
    IReadOnlyList<string> MissingInformation
);

public sealed record RedFlagResponse(string Guideline, string Rule, IReadOnlyList<string> Evidence);

public sealed record LevelResponse(ProposalOutcome Outcome, Urgency? Urgency)
{
    public static LevelResponse? From(ProposedLevel? level) =>
        level is null ? null : new(level.Outcome, level.Urgency);
}

/// <param name="Tokens">Null when the provider did not report them.</param>
/// <param name="Replayed">The answer came from a recording, so the time is not the model's.</param>
public sealed record StepResponse(
    TriageStepKind Kind,
    long DurationMs,
    int ModelCalls,
    long? Tokens,
    bool Replayed
);

public sealed record InvestigationResponse(
    IReadOnlyList<LookupResponse> Lookups,
    IReadOnlyList<SourceResponse> Sources,
    bool LimitReached
);

public sealed record LookupResponse(
    string Title,
    string? Query,
    bool Succeeded,
    IReadOnlyList<string> SourceIds,
    long? DurationMs
);

public sealed record SourceResponse(string Id, string Title, string Text);

public sealed record DecisionResponse(
    DecisionAction Action,
    ProposalOutcome Outcome,
    Urgency? Urgency,
    string? Reason,
    string DecidedBy,
    DateTimeOffset DecidedAt
)
{
    public static DecisionResponse? From(ClinicianDecision? decision) =>
        decision is null
            ? null
            : new(
                decision.Action,
                decision.Outcome,
                decision.Urgency,
                decision.Reason,
                decision.DecidedBy,
                decision.DecidedAt
            );
}

/// <summary>Where a citation is in its source. Boxes are present only for quotes from a PDF letter.</summary>
public sealed record LocatedCitation(
    string SourceId,
    string Quote,
    int Start,
    int Length,
    IReadOnlyList<BoxResponse> Boxes
);

/// <summary>A word on a PDF page. Positions are fractions of the page, from the top left.</summary>
public sealed record BoxResponse(
    int Start,
    int Page,
    double X,
    double Y,
    double Width,
    double Height
)
{
    public static BoxResponse From(LetterWord word) =>
        new(word.Start, word.Page, word.X, word.Y, word.Width, word.Height);
}

/// <summary>One line of a referral's history.</summary>
public sealed record HistoryEntry(
    ReferralStatus Status,
    DateTimeOffset At,
    LevelResponse? Proposed,
    LevelResponse? RaisedFrom,
    IReadOnlyList<string> RedFlags,
    IReadOnlyList<string> Problems,
    DecisionResponse? Decision,
    string? Model,
    string? Error
)
{
    public static HistoryEntry From(TriageEvent item) =>
        new(
            item.Status,
            item.At,
            item.Review?.Proposal is { } proposal
                ? new LevelResponse(proposal.Outcome, proposal.Urgency)
                : null,
            LevelResponse.From(item.Review?.RaisedFrom),
            [.. item.Review?.RedFlags.Select(f => f.Rule) ?? []],
            item.Review?.Problems ?? [],
            DecisionResponse.From(item.Decision),
            item.Model,
            item.Error
        );
}

public sealed record StatusUpdate(ReferralStatus Status, DateTimeOffset At);
