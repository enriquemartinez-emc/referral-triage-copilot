using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Triage.Core.Domain;

namespace Triage.Core.Safety;

/// <summary>What we know about the patient that must not reach a hosted model.</summary>
public sealed record PatientIdentity(string Id, string Name, DateOnly DateOfBirth);

/// <summary>
/// Replaces identifying details with placeholders before text goes to the model. It finds what we know from the
/// record, and common patterns. A name we do not know, such as a relative's, can slip through, so masking lowers
/// the risk but does not make a letter anonymous.
/// </summary>
public sealed partial class IdentifierMask
{
    private const string Name = "[NAME]";
    private const string Number = "[NUMBER]";
    private const string Address = "[ADDRESS]";

    private static readonly string[] BirthDateFormats =
    [
        "yyyy-MM-dd",
        "dd/MM/yyyy",
        "d/M/yyyy",
        "MM/dd/yyyy",
        "M/d/yyyy",
        "dd/MM/yy",
        "dd.MM.yyyy",
        "d.M.yyyy",
        "dd-MM-yyyy",
        "d MMMM yyyy",
        "dd MMMM yyyy",
        "d MMM yyyy",
        "dd MMM yyyy",
        "MMMM d, yyyy",
        "MMMM d yyyy",
    ];

    private readonly List<(Regex Pattern, string Placeholder)> _rules;

    /// <param name="sender">Who wrote the letter, because letters are often signed.</param>
    public IdentifierMask(PatientIdentity patient, string sender)
    {
        var senderParts = sender.Split(',', StringSplitOptions.TrimEntries);
        _rules =
        [
            (Literal([patient.Id]), Number),
            (
                Literal(
                    BirthDateFormats.Select(f =>
                        patient.DateOfBirth.ToString(f, CultureInfo.InvariantCulture)
                    )
                ),
                "[DATE OF BIRTH]"
            ),
            .. NameRules(patient.Name),
            .. NameRules(Title().Replace(senderParts[0], "")),
            (Literal(senderParts.Skip(1)), Address),
            (TitledName(), Name),
            (Email(), "[EMAIL]"),
            (LabelledNumber(), Number),
            (LongNumber(), Number),
            (StreetOrPostcode(), Address),
        ];
    }

    public MaskedText Apply(string text)
    {
        var found = _rules
            .SelectMany(rule =>
                rule.Pattern.Matches(text)
                    .Select(m => m.Groups["value"] is { Success: true } value ? value : m)
                    .Where(g => g.Length > 0)
                    .Select(g => (g.Index, g.Length, rule.Placeholder))
            )
            .OrderBy(f => f.Index)
            .ThenByDescending(f => f.Length);

        var masked = new StringBuilder();
        var replacements = new List<Replacement>();
        var position = 0;
        foreach (var (index, length, placeholder) in found)
        {
            var end = index + length;
            if (index < position)
            {
                // Two finds overlap: stretch the first, so no part of the second is left over.
                if (end > position)
                {
                    replacements[^1] = replacements[^1] with { End = end };
                    position = end;
                }

                continue;
            }

            masked.Append(text, position, index - position);
            replacements.Add(new Replacement(masked.Length, placeholder.Length, index, end));
            masked.Append(placeholder);
            position = end;
        }

        masked.Append(text, position, text.Length - position);
        return new MaskedText(text, masked.ToString(), replacements);
    }

    /// <summary>
    /// The full name in any case, and each part only when capitalised, so "brown" stays readable when the
    /// patient is called Brown.
    /// </summary>
    private static IEnumerable<(Regex, string)> NameRules(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length > 1)
            .ToArray();
        yield return (Literal([name]), Name);
        yield return (
            Literal(
                parts.Concat(parts.Select(p => p.ToUpperInvariant())),
                RegexOptions.CultureInvariant
            ),
            Name
        );
    }

    private static Regex Literal(
        IEnumerable<string> values,
        RegexOptions options = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase
    )
    {
        var alternatives = values
            .Where(v => v.Length > 0)
            .Distinct()
            .OrderByDescending(v => v.Length)
            .Select(v =>
                string.Join(
                    @"\s+",
                    v.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape)
                )
            )
            .ToList();

        // An empty list must match nothing.
        return new Regex(
            alternatives.Count == 0
                ? "(?!)"
                : $@"(?<!\w)(?:{string.Join('|', alternatives)})(?!\w)",
            options
        );
    }

    [GeneratedRegex(@"^(?:Dr|Mr|Mrs|Ms|Miss|Mx|Prof|Professor|Sister|Nurse)\b\.?\s*")]
    private static partial Regex Title();

    // The title stays, because it says who is meant. A name never continues after a blank line.
    [GeneratedRegex(
        @"\b(?:Dr|Mr|Mrs|Ms|Miss|Mx|Prof|Professor|Sister|Nurse)\b\.?(?:[ ]|\n(?!\n))(?<value>\p{Lu}[\p{L}'’-]*\.?(?:[ ]\p{Lu}[\p{L}'’-]+){0,2})"
    )]
    private static partial Regex TitledName();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+")]
    private static partial Regex Email();

    /// <summary>For example "Hospital no. AB12345".</summary>
    [GeneratedRegex(
        @"\b(?:NHS|MRN|hospital|patient|record|insurance|passport|social\s+security)\s*(?:(?:number|no|id|ref)\b\.?)?\s*[:#]?\s*(?<value>[A-Z]{0,4}-?\d[\d -]{3,}\d)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex LabelledNumber();

    /// <summary>Phone and ID numbers: nine digits or more. Clinical values and dates are shorter.</summary>
    [GeneratedRegex(@"(?<![\w/.])\+?\(?\d(?:[ ()-]{0,2}\d){8,}(?![\w/])")]
    private static partial Regex LongNumber();

    [GeneratedRegex(
        @"\b\d{1,4}[A-Za-z]?[ ](?:\p{Lu}[\p{L}'’-]+[ ]){1,3}(?:Street|St|Road|Rd|Avenue|Ave|Lane|Drive|Close|Way|Court)\b|\b[A-Z]{1,2}\d[A-Z\d]?[ ]\d[A-Z]{2}\b"
    )]
    private static partial Regex StreetOrPostcode();
}

/// <param name="MaskedStart">Where the placeholder starts in the masked text.</param>
/// <param name="Start">Where the replaced text starts in the original.</param>
/// <param name="End">Where the replaced text ends in the original.</param>
internal sealed record Replacement(int MaskedStart, int MaskedLength, int Start, int End);

/// <summary>A text with placeholders that remembers where they came from.</summary>
public sealed class MaskedText
{
    private readonly string _original;
    private readonly IReadOnlyList<Replacement> _replacements;

    internal MaskedText(string original, string text, IReadOnlyList<Replacement> replacements)
    {
        _original = original;
        Text = text;
        _replacements = replacements;
    }

    /// <summary>What the model may see.</summary>
    public string Text { get; }

    /// <summary>Turns a quote from the masked text back into the words of the original.</summary>
    /// <returns>Null when the quote is not in the masked text.</returns>
    public string? Restore(string quote)
    {
        if (QuoteFinder.Find(Text, quote) is not { } span)
        {
            return null;
        }

        return _original[
            ToOriginal(span.Start, atEnd: false)..ToOriginal(span.Start + span.Length, atEnd: true)
        ];
    }

    /// <summary>A position inside a placeholder moves to its edge, so names are never cut in half.</summary>
    private int ToOriginal(int position, bool atEnd)
    {
        var shift = 0;
        foreach (var r in _replacements)
        {
            var maskedEnd = r.MaskedStart + r.MaskedLength;
            if (position <= r.MaskedStart)
            {
                break;
            }

            if (position < maskedEnd)
            {
                return atEnd ? r.End : r.Start;
            }

            shift = r.End - maskedEnd;
        }

        return position + shift;
    }
}
