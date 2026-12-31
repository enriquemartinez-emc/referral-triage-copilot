using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Referrals.Responses;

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
