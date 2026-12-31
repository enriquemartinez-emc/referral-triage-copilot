using Triage.Core.Domain;
using Triage.Core.Letters;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Referrals;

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

public static class CitationLocator
{
    public static List<LocatedCitation> Locate(
        TriageReview? review,
        string letterText,
        IReadOnlyList<LetterWord> words
    )
    {
        var located = new List<LocatedCitation>();
        foreach (var citation in review?.Proposal?.Citations ?? [])
        {
            var inLetter = citation.SourceId == Citation.LetterSource;
            var text = inLetter
                ? letterText
                : review!
                    .Investigation.Sources.FirstOrDefault(s => s.Id == citation.SourceId)
                    ?.Text;
            if (text is null || QuoteFinder.Find(text, citation.Quote) is not { } span)
            {
                continue;
            }

            located.Add(
                new LocatedCitation(
                    citation.SourceId,
                    citation.Quote,
                    span.Start,
                    span.Length,
                    inLetter
                        ?
                        [
                            .. words
                                .Where(w =>
                                    w.Start < span.Start + span.Length
                                    && span.Start < w.Start + w.Length
                                )
                                .Select(BoxResponse.From),
                        ]
                        : []
                )
            );
        }

        return located;
    }
}
