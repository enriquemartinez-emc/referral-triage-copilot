using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Triage.Api.Persistence;

namespace Triage.Api.Features.Referrals;

/// <summary>The PDF a letter was read from.</summary>
internal static class DownloadPdf
{
    public static async Task<Results<FileContentHttpResult, NotFound>> HandleAsync(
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
