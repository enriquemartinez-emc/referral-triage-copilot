using Microsoft.Agents.AI.Workflows;
using Triage.Core.Domain;
using Triage.Core.Safety;

namespace Triage.Core.Workflow;

/// <summary>
/// Applies the red-flag rules after the model has answered. The rules do not depend on the model: they run on
/// every letter, and read the medicine list themselves when the model did not.
/// </summary>
internal sealed class CheckExecutor(IClinicalToolsProvider provider, InvestigationLimits limits)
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
            ?.Text
            ?? await ReadMedicinesAsync(letter.PatientId, cancellationToken);

        return review.WithRedFlags(RedFlagRules.Find(letter.Text, medicines));
    }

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
