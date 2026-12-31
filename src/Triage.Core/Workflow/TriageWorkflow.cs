using System.Runtime.ExceptionServices;
using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;

namespace Triage.Core.Workflow;

/// <summary>
/// Letter, lookups, proposal, red-flag rules, then a pause until a clinician decides. The pause is a saved checkpoint, so it can last
/// days and survive restarts. There is no path to a result that skips the clinician.
/// </summary>
public sealed class TriageWorkflow(
    IChatClient chatClient,
    IClinicalToolsProvider clinicalTools,
    JsonCheckpointStore checkpoints,
    InvestigationLimits? limits = null
)
{
    private static readonly RequestPort<TriageReview, ClinicianDecision> ClinicianPort =
        RequestPort.Create<TriageReview, ClinicianDecision>("clinician");

    private readonly CheckpointManager _checkpoints = CheckpointManager.CreateJson(
        checkpoints,
        JsonSerializerOptions.Web
    );

    /// <summary>Runs until the clinician is needed.</summary>
    public async Task<TriageReview> StartAsync(
        ReferralLetter letter,
        string sessionId,
        CancellationToken cancellationToken
    )
    {
        await using var run = await InProcessExecution.RunStreamingAsync(
            Build(),
            letter,
            _checkpoints,
            sessionId,
            cancellationToken
        );

        TriageReview? review = null;
        await foreach (
            var update in run.WatchStreamAsync(blockOnPendingRequest: false, cancellationToken)
        )
        {
            ThrowIfFailed(update);
            if (
                update is RequestInfoEvent request
                && request.Request.TryGetDataAs(out TriageReview? data)
            )
            {
                review = data;
            }
        }

        return review
            ?? throw new InvalidOperationException(
                "The workflow ended without asking a clinician."
            );
    }

    /// <summary>Continues a paused run with the clinician's decision and returns the final result.</summary>
    public async Task<ClinicianDecision> DecideAsync(
        string sessionId,
        ClinicianDecision decision,
        CancellationToken cancellationToken
    )
    {
        var checkpoint = await _checkpoints.GetLatestCheckpointAsync(sessionId, cancellationToken)
            ?? throw new InvalidOperationException("There is no paused workflow for this session.");

        await using var run = await InProcessExecution.ResumeStreamingAsync(
            Build(),
            checkpoint,
            _checkpoints,
            cancellationToken
        );

        await foreach (var update in run.WatchStreamAsync(cancellationToken))
        {
            ThrowIfFailed(update);
            switch (update)
            {
                case RequestInfoEvent request:
                    await run.SendResponseAsync(request.Request.CreateResponse(decision));
                    break;
                case WorkflowOutputEvent output when output.Is(out ClinicianDecision? final):
                    return final!;
            }
        }

        throw new InvalidOperationException("The workflow ended without a decision.");
    }

    private Microsoft.Agents.AI.Workflows.Workflow Build()
    {
        var effectiveLimits = limits ?? InvestigationLimits.Default;
        var investigate = new InvestigateExecutor(chatClient, clinicalTools, effectiveLimits);
        var propose = new ProposeExecutor(chatClient);
        var check = new CheckExecutor(clinicalTools, effectiveLimits);
        var finish = new FinishExecutor();

        return new WorkflowBuilder(investigate)
            .AddEdge(investigate, propose)
            .AddEdge(propose, check)
            .AddEdge(check, ClinicianPort)
            .AddEdge(ClinicianPort, finish)
            .WithOutputFrom(finish)
            .Build();
    }

    private static void ThrowIfFailed(WorkflowEvent update)
    {
        var error = update switch
        {
            WorkflowErrorEvent e => e.Exception,
            ExecutorFailedEvent e => e.Data,
            _ => null,
        };

        if (error is not null)
        {
            ExceptionDispatchInfo.Throw(error);
        }
    }

    private sealed class FinishExecutor() : Executor<ClinicianDecision, ClinicianDecision>("finish")
    {
        public override ValueTask<ClinicianDecision> HandleAsync(
            ClinicianDecision message,
            IWorkflowContext context,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromResult(message);
    }
}
