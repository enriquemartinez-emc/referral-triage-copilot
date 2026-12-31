using Triage.Api.Persistence;
using Triage.Core.Domain;

namespace Triage.Api.Features.Referrals.Responses;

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
