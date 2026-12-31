using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;
using Triage.Core.Data;
using Triage.Core.Letters;

namespace Triage.Api.Referrals;

public sealed record NewReferral(string Id);

/// <summary>Adding a letter, and downloading its PDF.</summary>
internal static class LetterEndpoints
{
    /// <summary>Room for the largest PDF plus the other form fields.</summary>
    private const long MaxRequestBytes = PdfLetterReader.MaxBytes + 256 * 1024;

    public static void MapLetters(this RouteGroupBuilder referrals)
    {
        // No antiforgery token: the demo has no login, so there is no session for another site to misuse.
        referrals
            .MapPost("/", Add)
            .WithName("AddReferral")
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .DisableAntiforgery();
        referrals.MapGet("/{id}/pdf", Download).WithName("GetReferralPdf");
    }

    private static async Task<Results<Created<NewReferral>, ValidationProblem>> Add(
        [FromForm] LetterForm form,
        TriageDbContext db,
        SyntheticData data,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var (letter, errors) = await form.ReadAsync(data, cancellationToken);
        if (letter is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var content = letter.Content;
        var referral = new Referral
        {
            Id = $"U-{Guid.NewGuid():N}",
            PatientId = letter.PatientId,
            Subject = letter.Subject,
            From = letter.From,
            ReceivedAt = clock.GetUtcNow(),
            LetterText = content.Visible,
            HiddenText = content.Hidden.Length > 0 ? content.Hidden : null,
            Suspicious = LetterScreening.IsSuspicious(content.Visible, content.Hidden),
        };
        db.Referrals.Add(referral);
        if (content.Pdf is { } pdf)
        {
            db.Pdfs.Add(
                new LetterPdf
                {
                    ReferralId = referral.Id,
                    Content = pdf,
                    Words = content.Words,
                }
            );
        }

        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Created($"/api/referrals/{referral.Id}", new NewReferral(referral.Id));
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
