using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Referrals.Responses;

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
