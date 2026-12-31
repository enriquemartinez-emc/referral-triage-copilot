using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Triage.Api.Features.Triage.Agent;
using Triage.Api.Persistence;
using Triage.Core.Ai;
using Triage.Core.Data;
using Triage.Core.Domain;
using Triage.Core.Safety;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Triage;

public enum StartResult
{
    Started,
    NotFound,
    AlreadyStarted,
}

public enum DecisionResult
{
    Saved,
    NotFound,
    NotWaiting,
    NothingToApprove,

    /// <summary>Someone else decided, or triage was started again.</summary>
    Changed,
}

/// <summary>Moves a referral between states. Each change is a single conditional update, so two requests cannot both win.</summary>
public sealed class TriageService(
    TriageDbContext db,
    TriageWorkflow workflow,
    TriageQueue queue,
    SyntheticData data,
    IOptions<AiOptions> ai,
    TimeProvider clock,
    ILogger<TriageService> logger
)
{
    /// <summary>There is no login in this demo, so every decision is made by the same fictional clinician.</summary>
    private const string DemoClinician = "Demo clinician";

    public async Task<StartResult> StartAsync(string id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var started = await db
            .Referrals.Where(r =>
                r.Id == id && (r.Status == ReferralStatus.New || r.Status == ReferralStatus.Failed)
            )
            .ExecuteUpdateAsync(
                set => set.SetProperty(r => r.Status, ReferralStatus.Processing),
                cancellationToken
            );
        if (started == 0)
        {
            return await db.Referrals.AnyAsync(r => r.Id == id, cancellationToken)
                ? StartResult.AlreadyStarted
                : StartResult.NotFound;
        }

        await AddEventAsync(NewEvent(id, ReferralStatus.Processing), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        queue.Add(id);
        return StartResult.Started;
    }

    /// <summary>Asks the model for a proposal. Called by the background worker.</summary>
    public async Task ProposeAsync(string id, CancellationToken cancellationToken)
    {
        var referral = await db.Referrals.SingleAsync(r => r.Id == id, cancellationToken);
        if (referral.Status != ReferralStatus.Processing)
        {
            return;
        }

        // A new session each time, so a retry never continues from a failed run.
        string? error = null;
        referral.SessionId = Guid.NewGuid().ToString("N");
        try
        {
            var letter = new ReferralLetter(
                referral.Id,
                referral.PatientId,
                referral.Subject,
                referral.From,
                referral.ReceivedAt,
                referral.LetterText
            );

            var patient = data.Patients[referral.PatientId];

            // Saved first, so an emergency stands out even if the model is slow or down.
            var flags = await workflow.FindRedFlagsAsync(letter, cancellationToken);
            referral.SetReview(
                flags.Count > 0 ? new TriageReview(null, []).WithRedFlags(flags) : null
            );
            await db.SaveChangesAsync(cancellationToken);

            var review = await workflow.StartAsync(
                new TriageRequest(
                    letter,
                    new PatientIdentity(patient.Id, patient.Name, patient.DateOfBirth)
                ),
                referral.SessionId,
                cancellationToken
            );
            referral.SetReview(review);
            referral.Status = ReferralStatus.AwaitingDecision;
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            // Only the type: provider error messages can repeat parts of the prompt.
            logger.LogError(
                "Proposal for referral {ReferralId} failed with {ErrorType}",
                id,
                e.GetType().Name
            );
            referral.Status = ReferralStatus.Failed;
            error = e.GetType().Name;
        }

        await AddEventAsync(
            NewEvent(
                id,
                referral.Status,
                referral.Review,
                model: $"{ai.Value.Provider}: {ai.Value.Model}",
                error: error
            ),
            cancellationToken
        );
        if (error is not null)
        {
            TriageMetrics.Failures.Add(1);
        }
        else if (referral.Review?.Proposal is not null)
        {
            TriageMetrics.Proposals.Add(
                1,
                new KeyValuePair<string, object?>("raised", referral.Review.RaisedFrom is not null)
            );
        }
    }

    public async Task<DecisionResult> DecideAsync(
        string id,
        DecisionRequest request,
        CancellationToken cancellationToken
    )
    {
        var referral = await db
            .Referrals.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (referral is null)
        {
            return DecisionResult.NotFound;
        }

        if (referral.Status is not (ReferralStatus.AwaitingDecision or ReferralStatus.Failed))
        {
            return DecisionResult.NotWaiting;
        }

        var decision = CreateDecision(request, referral.Review?.Proposal);
        if (decision is null)
        {
            return DecisionResult.NothingToApprove;
        }

        // After a failure there is no paused workflow to resume: the clinician decides without the model.
        var final = referral
            is { Status: ReferralStatus.AwaitingDecision, SessionId: { } sessionId }
            ? await workflow.DecideAsync(sessionId, decision, cancellationToken)
            : decision;

        // The workflow has no side effects, so if two decisions race, only the first saved one counts.
        // The same check refuses a decision when triage was started again in the meantime.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var saved = await db
            .Referrals.Where(r => r.Id == id && r.Status == referral.Status)
            .ExecuteUpdateAsync(
                set =>
                    set.SetProperty(r => r.Status, ReferralStatus.Decided)
                        .SetProperty(r => r.Decision, final)
                        .SetProperty(r => r.Outcome, final.Outcome)
                        .SetProperty(r => r.Urgency, final.Urgency),
                cancellationToken
            );
        if (saved == 0)
        {
            return DecisionResult.Changed;
        }

        await AddEventAsync(
            NewEvent(id, ReferralStatus.Decided, decision: final),
            cancellationToken
        );
        await transaction.CommitAsync(cancellationToken);

        var kind =
            referral.Review?.Proposal is null ? "without_proposal"
            : final.Action == DecisionAction.Approve ? "approved"
            : "overridden";
        TriageMetrics.Decisions.Add(1, new KeyValuePair<string, object?>("kind", kind));
        return DecisionResult.Saved;
    }

    /// <param name="request">Already validated, see <see cref="DecisionRequest.Validate"/>.</param>
    private ClinicianDecision? CreateDecision(DecisionRequest request, TriageProposal? proposal)
    {
        var now = clock.GetUtcNow();
        return request.Action == DecisionAction.Approve
            ? proposal is null
                ? null
                : ClinicianDecision.Approve(proposal, DemoClinician, now)
            : new ClinicianDecision(
                DecisionAction.Override,
                request.Outcome!.Value,
                request.Urgency,
                request.Reason!.Trim(),
                DemoClinician,
                now
            );
    }

    private TriageEvent NewEvent(
        string id,
        ReferralStatus status,
        TriageReview? review = null,
        ClinicianDecision? decision = null,
        string? model = null,
        string? error = null
    ) =>
        new()
        {
            ReferralId = id,
            Status = status,
            At = clock.GetUtcNow(),
            Review = review,
            Decision = decision,
            Model = model,
            Error = error,
        };

    private async Task AddEventAsync(TriageEvent item, CancellationToken cancellationToken)
    {
        db.Events.Add(item);
        await db.SaveChangesAsync(cancellationToken);
    }
}
