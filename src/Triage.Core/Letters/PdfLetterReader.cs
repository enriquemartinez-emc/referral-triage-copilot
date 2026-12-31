using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Util;

namespace Triage.Core.Letters;

/// <summary>
/// A word's place in the text and on the page. The box uses fractions of the page size, measured from the
/// top left, so it fits the page at any zoom.
/// </summary>
public sealed record LetterWord(
    int Start,
    int Length,
    int Page,
    double X,
    double Y,
    double Width,
    double Height
);

/// <param name="Text">What a reader sees. Empty when the PDF has no visible text, for example when it is a scan.</param>
/// <param name="HiddenText">Text in the file that a reader cannot see. It is never given to the model.</param>
public sealed record PdfLetter(string Text, IReadOnlyList<LetterWord> Words, string HiddenText);

/// <summary>The file cannot be used. The message is safe to show to the person who uploaded it.</summary>
public sealed class LetterRejectedException(string message) : Exception(message);

/// <summary>Reads text with positions from a PDF. Files come from outside, so size and shape are limited.</summary>
public static class PdfLetterReader
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxPages = 10;
    public const int MaxCharacters = 20_000;

    public static PdfLetter Read(byte[] file)
    {
        if (file.Length > MaxBytes)
        {
            throw new LetterRejectedException("The file is larger than 5 MB.");
        }

        if (!file.AsSpan().StartsWith("%PDF-"u8))
        {
            throw new LetterRejectedException("The file is not a PDF.");
        }

        try
        {
            using var document = PdfDocument.Open(file);
            return document.NumberOfPages > MaxPages
                ? throw new LetterRejectedException($"The PDF has more than {MaxPages} pages.")
                : ReadWords(document);
        }
        catch (Exception e) when (e is not (LetterRejectedException or OutOfMemoryException))
        {
            throw new LetterRejectedException(
                "The PDF could not be read. It may be damaged or protected."
            );
        }
    }

    private static PdfLetter ReadWords(PdfDocument document)
    {
        var text = new StringBuilder();
        var words = new List<LetterWord>();
        var hidden = new List<string>();
        var hiddenLength = 0;
        (int Page, Word Word)? previous = null;

        foreach (var page in document.GetPages())
        {
            var area = page.CropBox.Bounds;
            // Split before forming words, so hidden letters cannot change a visible word.
            var visibility = new PageVisibility(page);
            var letters = page.Letters.ToLookup(visibility.IsHidden);
            foreach (var word in DefaultWordExtractor.Instance.GetWords([.. letters[true]]))
            {
                AddHidden(word.Text);
            }

            foreach (var word in DefaultWordExtractor.Instance.GetWords([.. letters[false]]))
            {
                var (visible, invisible) = LetterScreening.RemoveInvisible(word.Text);
                AddHidden(invisible);
                if (visible.Length == 0)
                {
                    continue;
                }

                text.Append(Separator(previous, page.Number, word));
                CheckLength(text.Length + visible.Length);

                var box = word.BoundingBox;
                words.Add(
                    new LetterWord(
                        text.Length,
                        visible.Length,
                        page.Number,
                        (box.Left - area.Left) / area.Width,
                        (area.Top - box.Top) / area.Height,
                        box.Width / area.Width,
                        box.Height / area.Height
                    )
                );
                text.Append(visible);
                previous = (page.Number, word);
            }
        }

        if (words.Count > 0)
        {
            text.Append('\n');
        }

        return new PdfLetter(text.ToString(), words, string.Join(' ', hidden));

        void AddHidden(string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                hiddenLength += value.Length + 1;
                CheckLength(hiddenLength);
                hidden.Add(value);
            }
        }
    }

    private static void CheckLength(int length)
    {
        if (length > MaxCharacters)
        {
            throw new LetterRejectedException("The letter is too long.");
        }
    }

    /// <summary>Joins wrapped lines with a space and starts a new paragraph after a larger gap.</summary>
    private static string Separator((int Page, Word Word)? previous, int page, Word word)
    {
        if (previous is not { } last)
        {
            return "";
        }

        // Baselines, because box heights vary: "on" is lower than "By".
        var drop = last.Word.Letters[0].StartBaseLine.Y - word.Letters[0].StartBaseLine.Y;
        var size = word.Letters[0].PointSize;

        return page != last.Page || drop < -size || drop > 1.8 * size ? "\n\n" : " ";
    }
}
