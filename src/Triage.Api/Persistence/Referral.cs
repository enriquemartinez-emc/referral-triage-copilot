namespace Triage.Api.Persistence;

public enum ReferralStatus
{
    New,
}

/// <summary>A referral letter and its progress through triage.</summary>
public sealed class Referral
{
    public required string Id { get; init; }

    public required string PatientId { get; init; }

    public required string Subject { get; init; }

    public required string From { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public required string LetterText { get; init; }

    public ReferralStatus Status { get; set; } = ReferralStatus.New;
}
