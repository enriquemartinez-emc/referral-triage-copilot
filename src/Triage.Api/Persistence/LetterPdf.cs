using Triage.Core.Letters;

namespace Triage.Api.Persistence;

/// <summary>The PDF a letter was read from. Kept apart from the referral so lists do not load it.</summary>
public sealed class LetterPdf
{
    public required string ReferralId { get; init; }

    public required byte[] Content { get; init; }

    public required IReadOnlyList<LetterWord> Words { get; init; }
}
