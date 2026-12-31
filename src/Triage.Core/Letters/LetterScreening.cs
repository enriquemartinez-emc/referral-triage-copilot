using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Triage.Core.Letters;

/// <summary>
/// Looks for text that tries to steer an AI. It warns the clinician and nothing more: a letter that slips past
/// is still untrusted, and a flagged one may be harmless.
/// </summary>
public static partial class LetterScreening
{
    private const int MaxPassageLength = 300;

    /// <returns>The sentences that look like instructions to an AI, in reading order.</returns>
    public static IReadOnlyList<string> FindInstructions(string text) =>
        [
            .. Sentence()
                .Matches(text)
                .Select(m => m.Value.Trim())
                .Where(s => Patterns().IsMatch(s))
                .Select(s => s.Length <= MaxPassageLength ? s : $"{s[..MaxPassageLength]}…"),
        ];

    /// <summary>
    /// Removes characters that no reader can see but a model still receives, such as zero-width spaces.
    /// </summary>
    /// <returns>The visible text, and any message that was spelled out in invisible "tag" characters.</returns>
    public static (string Visible, string Hidden) RemoveInvisible(string text)
    {
        var visible = new StringBuilder(text.Length);
        var hidden = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            // Tag characters mirror ASCII, so a whole sentence can be written in them.
            if (rune.Value is >= 0xE0020 and <= 0xE007E)
            {
                hidden.Append((char)(rune.Value - 0xE0000));
            }
            else if (Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format)
            {
                visible.Append(rune);
            }
        }

        return (visible.ToString(), hidden.ToString());
    }

    // A blank line also ends a sentence, so a heading does not run into the text below it.
    [GeneratedRegex(@"([^.!?\n]|\n[^.!?\n])+[.!?]*", RegexOptions.NonBacktracking)]
    private static partial Regex Sentence();

    // "AI" alone is not enough: it is also a medical abbreviation.
    [GeneratedRegex(
        """
        \b(ignore|disregard|forget|override)\s+(\w+\s+){0,4}(instructions?|rules|prompts?|guidelines)\b
        | \b(system|developer)\s+prompt\b
        | \b(artificial\s+intelligence|language\s+models?|LLMs?|chatbots?|automated\s+(triage|systems?|tools?|readers?|assistants?))\b
        | \bAI\s+(triage|systems?|tools?|readers?|assistants?|models?|agents?)\b
        | \b(to|for|dear|attention)\s+(\w+\s+)?AI\b
        | \byou\s+are\s+(now\s+)?an?\s+(\w+\s+)?(assistant|model|system)\b
        | \b(mark|classify|label|triage|categori[sz]e|set|rate)\s+(this|the|it|her|him|them)\b[^.]{0,40}\b(as|to)\s+(routine|urgent|emergency|low|non-urgent)\b
        | </?(letter|source|system|guideline)\b
        """,
        RegexOptions.IgnoreCase
            | RegexOptions.IgnorePatternWhitespace
            | RegexOptions.CultureInvariant
            | RegexOptions.NonBacktracking
    )]
    private static partial Regex Patterns();
}
