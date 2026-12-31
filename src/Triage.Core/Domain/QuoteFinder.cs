using System.Text.RegularExpressions;

namespace Triage.Core.Domain;

/// <summary>A position in a source text.</summary>
public readonly record struct TextSpan(int Start, int Length);

public static class QuoteFinder
{
    /// <summary>
    /// Finds a quote in its source. Whitespace may differ, because line breaks move when text is extracted
    /// from a PDF. Case may differ, because models lower-case the start of a sentence when quoting it.
    /// Every word and punctuation mark must match.
    /// </summary>
    public static TextSpan? Find(string source, string quote)
    {
        var words = quote.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return null;
        }

        var match = Regex.Match(
            source,
            string.Join(@"\s+", words.Select(Regex.Escape)),
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

        return match.Success ? new TextSpan(match.Index, match.Length) : null;
    }
}
