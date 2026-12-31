namespace Triage.Core.Domain;

public sealed record ReferralLetter(
    string Id,
    string PatientId,
    string Subject,
    string From,
    DateTimeOffset ReceivedAt,
    string Text
);
