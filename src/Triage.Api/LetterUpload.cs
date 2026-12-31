using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;
using Triage.Core.Data;
using Triage.Core.Letters;

namespace Triage.Api;

public sealed record PatientOption(string Id, string Name);

public sealed record NewReferral(string Id);

/// <summary>Adding a letter, as a PDF or as pasted text.</summary>
public static class LetterUpload
{
    /// <summary>Room for the largest PDF plus the other form fields.</summary>
    private const long MaxRequestBytes = PdfLetterReader.MaxBytes + 256 * 1024;

    public static void MapLetterUpload(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/patients", Patients).WithTags("Patients").WithName("ListPatients");

        // No antiforgery token: the demo has no login, so there is no session for another site to misuse.
        app.MapPost("/api/referrals", Add)
            .WithTags("Referrals")
            .WithName("AddReferral")
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .DisableAntiforgery();

        app.MapGet("/api/referrals/{id}/pdf", Download)
            .WithTags("Referrals")
            .WithName("GetReferralPdf");
    }

    private static Ok<List<PatientOption>> Patients(SyntheticData data) =>
        TypedResults.Ok(
            data.Patients.Values.Select(p => new PatientOption(p.Id, p.Name))
                .OrderBy(p => p.Name)
                .ToList()
        );

    private static async Task<Results<Created<NewReferral>, ValidationProblem>> Add(
        [FromForm] string? patientId,
        [FromForm] string? subject,
        [FromForm] string? from,
        [FromForm] string? text,
        IFormFile? file,
        TriageDbContext db,
        SyntheticData data,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var errors = new Dictionary<string, string[]>();
        if (patientId is null || !data.Patients.ContainsKey(patientId))
        {
            errors["patientId"] = ["Choose a patient."];
        }

        CheckLine("subject", subject);
        CheckLine("from", from);

        PdfLetter? pdf = null;
        byte[] content = [];
        if (file is not null == !string.IsNullOrWhiteSpace(text))
        {
            errors["letter"] = ["Add a PDF or paste the text, not both."];
        }
        else if (file is not null)
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
            try
            {
                pdf = PdfLetterReader.Read(content);
            }
            catch (LetterRejectedException e)
            {
                errors["letter"] = [e.Message];
            }
        }
        else if (text!.Length > PdfLetterReader.MaxCharacters)
        {
            errors["letter"] = ["The letter is too long."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var (visible, hidden) = pdf is null
            ? LetterScreening.RemoveInvisible(text!.ReplaceLineEndings("\n"))
            : (pdf.Text, pdf.HiddenText);
        var referral = new Referral
        {
            Id = $"U-{Guid.NewGuid():N}",
            PatientId = patientId!,
            Subject = subject!.Trim(),
            From = from!.Trim(),
            ReceivedAt = clock.GetUtcNow(),
            LetterText = visible,
            HiddenText = hidden.Length > 0 ? hidden : null,
        };
        db.Referrals.Add(referral);
        if (pdf is not null)
        {
            db.Pdfs.Add(
                new LetterPdf
                {
                    ReferralId = referral.Id,
                    Content = content,
                    Words = pdf.Words,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Created($"/api/referrals/{referral.Id}", new NewReferral(referral.Id));

        void CheckLine(string field, string? value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 200)
            {
                errors[field] = ["Enter 1 to 200 characters."];
            }
        }
    }

    private static async Task<Results<FileContentHttpResult, NotFound>> Download(
        string id,
        TriageDbContext db,
        CancellationToken cancellationToken
    )
    {
        var content = await db
            .Pdfs.Where(p => p.ReferralId == id)
            .Select(p => p.Content)
            .SingleOrDefaultAsync(cancellationToken);

        return content is null
            ? TypedResults.NotFound()
            : TypedResults.File(content, "application/pdf");
    }
}
