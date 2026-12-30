using Triage.Core.Domain;
using Triage.Core.Letters;

namespace Triage.Api;

/// <summary>Where a citation is in the letter. Boxes are present only for PDF letters.</summary>
public sealed record LocatedCitation(
    string Quote,
    int Start,
    int Length,
    IReadOnlyList<LetterWord> Boxes
);

public static class CitationLocator
{
    public static List<LocatedCitation> Locate(
        TriageProposal? proposal,
        string letterText,
        IReadOnlyList<LetterWord> words
    ) =>
        [
            .. from citation in proposal?.Citations ?? []
            let span = QuoteFinder.Find(letterText, citation.Quote)
            where span is not null
            select new LocatedCitation(
                citation.Quote,
                span.Value.Start,
                span.Value.Length,
                [
                    .. words.Where(w =>
                        w.Start < span.Value.Start + span.Value.Length
                        && span.Value.Start < w.Start + w.Length
                    ),
                ]
            ),
        ];
}
