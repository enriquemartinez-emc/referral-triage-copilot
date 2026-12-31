using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Referrals.Responses;

public sealed record LevelResponse(ProposalOutcome Outcome, Urgency? Urgency)
{
    public static LevelResponse? From(ProposedLevel? level) =>
        level is null ? null : new(level.Outcome, level.Urgency);
}
