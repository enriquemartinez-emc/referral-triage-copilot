using Triage.Core.Domain;
using Triage.Core.Letters;
using Triage.Core.Workflow;

namespace Triage.Api.Referrals;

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
