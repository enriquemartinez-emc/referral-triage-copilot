using Microsoft.Agents.AI.Workflows;
using Triage.Core.Domain;
using Triage.Core.Safety;

namespace Triage.Core.Workflow;

/// <summary>
/// Applies the red-flag rules after the model has answered. The rules do not depend on the model: they run on
/// every letter, and read the patient record themselves when the model did not.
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

        var meter = new StepMeter(TriageStepKind.Check);
        var record = review
            .Investigation.Sources.FirstOrDefault(s => s.Id == InvestigateExecutor.RecordSource)
            ?.Text;

        var flagged = review.WithRedFlags(
            await redFlags.FindAsync(letter, record, cancellationToken)
        );
        return flagged with { Steps = [.. flagged.Steps, meter.Finish()] };
    }
}

/// <summary>Runs the red-flag rules on a letter, with the patient record.</summary>
internal sealed class RedFlagCheck(IClinicalToolsProvider provider, InvestigationLimits limits)
{
    /// <param name="record">The patient record, or null to read it now.</param>
    public async Task<IReadOnlyList<RedFlag>> FindAsync(
        ReferralLetter letter,
        string? record,
        CancellationToken cancellationToken
    ) =>
        RedFlagRules.Find(
            letter.Text,
            record ?? await ReadRecordAsync(letter.PatientId, cancellationToken)
        );

    private async Task<string?> ReadRecordAsync(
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
                InvestigateExecutor.RecordTool,
                new Dictionary<string, object?>(),
                timeout.Token
            );
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The rules treat an unreadable record as a reason for caution.
            return null;
        }
    }
}
