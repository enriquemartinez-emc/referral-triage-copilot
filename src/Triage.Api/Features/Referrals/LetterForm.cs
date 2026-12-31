using Triage.Core.Data;
using Triage.Core.Letters;

namespace Triage.Api.Features.Referrals;

/// <summary>A new letter as it arrives: a PDF or pasted text.</summary>
public sealed class LetterForm
{
    private const int MaxLineLength = 200;

    public string? PatientId { get; set; }

    public string? Subject { get; set; }

    public string? From { get; set; }

    public string? Text { get; set; }

    public IFormFile? File { get; set; }

    /// <returns>The letter, or null and the problems per field.</returns>
    public async Task<(NewLetter? Letter, Dictionary<string, string[]> Errors)> ReadAsync(
        SyntheticData data,
        CancellationToken cancellationToken
    )
    {
        var errors = new Dictionary<string, string[]>();
        if (PatientId is null || !data.Patients.ContainsKey(PatientId))
        {
            errors["patientId"] = ["Choose a patient."];
        }

        CheckLine("subject", Subject);
        CheckLine("from", From);

        LetterContent? content = null;
        try
        {
            content = await ReadContentAsync(cancellationToken);
        }
        catch (LetterRejectedException e)
        {
            errors["letter"] = [e.Message];
        }

        return errors.Count > 0
            ? (null, errors)
            : (new NewLetter(PatientId!, Subject!.Trim(), From!.Trim(), content!), errors);

        void CheckLine(string field, string? value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLineLength)
            {
                errors[field] = [$"Enter 1 to {MaxLineLength} characters."];
            }
        }
    }

    private async Task<LetterContent> ReadContentAsync(CancellationToken cancellationToken)
    {
        if (File is not null == !string.IsNullOrWhiteSpace(Text))
        {
            throw new LetterRejectedException("Add a PDF or paste the text, not both.");
        }

        if (File is not null)
        {
            using var buffer = new MemoryStream();
            await File.CopyToAsync(buffer, cancellationToken);
            var bytes = buffer.ToArray();
            var pdf = PdfLetterReader.Read(bytes);
            return new LetterContent(pdf.Text, pdf.HiddenText, bytes, pdf.Words);
        }

        if (Text!.Length > PdfLetterReader.MaxCharacters)
        {
            throw new LetterRejectedException("The letter is too long.");
        }

        var (visible, hidden) = LetterScreening.RemoveInvisible(Text.ReplaceLineEndings("\n"));
        return new LetterContent(visible, hidden, null, []);
    }
}

/// <summary>A letter that passed every check.</summary>
public sealed record NewLetter(
    string PatientId,
    string Subject,
    string From,
    LetterContent Content
);

/// <param name="Pdf">Null for pasted text.</param>
public sealed record LetterContent(
    string Visible,
    string Hidden,
    byte[]? Pdf,
    IReadOnlyList<LetterWord> Words
);
