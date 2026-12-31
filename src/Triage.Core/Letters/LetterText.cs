using System.Text.RegularExpressions;

namespace Triage.Core.Letters;

internal static partial class LetterText
{
    private const int MaxPassageLength = 300;

    /// <summary>Splits text into sentences. A blank line also ends one, so a heading stays on its own.</summary>
    /// <returns>Each sentence on a single line.</returns>
    public static IReadOnlyList<string> Sentences(string text) =>
        [
            .. Sentence()
                .Matches(text)
                .Select(m => Whitespace().Replace(m.Value, " ").Trim())
                .Where(s => s.Length > 0),
        ];

    public static string Shorten(string passage) =>
        passage.Length <= MaxPassageLength ? passage : $"{passage[..MaxPassageLength]}…";

    [GeneratedRegex(@"([^.!?\n]|\n[^.!?\n])+[.!?]*", RegexOptions.NonBacktracking)]
    private static partial Regex Sentence();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
