using Microsoft.Agents.AI.Workflows;
using Triage.Core.Domain;
using Triage.Core.Safety;

namespace Triage.Core.Workflow;

/// <summary>
/// Applies the red-flag rules after the model has answered. The rules do not depend on the model: they run on
/// every letter, and read the medicine list themselves when the model did not.
/// </summary>
internal sealed class CheckExecutor(RedFlagCheck redFlags)
    : Executor<ProposedLetter, TriageReview>("check")
{
    public override async ValueTask<TriageReview> HandleAsync(
        ProposedLetter message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default
    )
    {
        var (letter, review) = message;
        if (string.IsNullOrWhiteSpace(letter.Text))
        {
            return review;
        }

        var medicines = review
            .Investigation.Sources.FirstOrDefault(s => s.Id == InvestigateExecutor.MedicinesSource)
            ?.Text;

        return review.WithRedFlags(await redFlags.FindAsync(letter, medicines, cancellationToken));
    }
}

/// <summary>Runs the red-flag rules on a letter, with the medicine list from the patient record.</summary>
internal sealed class RedFlagCheck(IClinicalToolsProvider provider, InvestigationLimits limits)
{
    /// <param name="medicines">The medicine list, or null to read it now.</param>
    public async Task<IReadOnlyList<RedFlag>> FindAsync(
        ReferralLetter letter,
        string? medicines,
        CancellationToken cancellationToken
    ) =>
        RedFlagRules.Find(
            letter.Text,
            medicines ?? await ReadMedicinesAsync(letter.PatientId, cancellationToken)
        );

    private async Task<string?> ReadMedicinesAsync(
        string patientId,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limits.PerLookup);
        try
        {
            await using var clinical = await provider.OpenAsync(patientId, timeout.Token);
            return await clinical.CallAsync(
                InvestigateExecutor.MedicinesTool,
                new Dictionary<string, object?>(),
                timeout.Token
            );
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The rules treat an unreadable list as a reason for caution.
            return null;
        }
    }
}
