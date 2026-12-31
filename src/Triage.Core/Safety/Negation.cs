using System.Text.RegularExpressions;

namespace Triage.Core.Safety;

/// <summary>Recognises phrases such as "no fever, confusion or weakness".</summary>
internal static partial class Negation
{
    /// <summary>
    /// How far a negation reaches. Short on purpose: ignoring a real emergency is worse than a false alarm.
    /// </summary>
    private const int MaxWords = 6;

    public static bool Precedes(string sentence, int position)
    {
        // "No fever but a stiff neck" and "no fever, and he has a stiff neck" start a new statement.
        var statement = Break().Split(sentence[..position])[^1];
        var words = statement.Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeLast(MaxWords);

        return words.Any(w => Word().IsMatch(w));
    }

    [GeneratedRegex(
        @"\b(?:but|however|although|though|yet|has|had|with|she|he|they)\b|[;:]|,\s*and\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex Break();

    [GeneratedRegex(
        @"^(?:no|not|nor|never|without|denies|denied|deny|cannot|\w+n['’]t)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex Word();
}
