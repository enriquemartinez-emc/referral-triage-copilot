using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;
using Triage.Core.Workflow;

namespace Triage.UnitTests;

public class TriageWorkflowTests
{
    private static readonly ReferralLetter Letter = new(
        "R-1",
        "P-1",
        "Subject",
        "Sender",
        DateTimeOffset.UnixEpoch,
        "She has chest pain at rest."
    );

    private static readonly TriageProposal Proposal = new(
        ProposalOutcome.Triage,
        Urgency.Emergency,
        "Cardiology",
        "Pain at rest.",
        [],
        [new Citation("letter", "chest pain at rest")]
    );

    private readonly InMemoryStore _store = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pauses_with_a_valid_proposal_for_the_clinician()
    {
        var review = await WorkflowAnswering(Proposal).StartAsync(Letter, "s1", Token);

        Assert.Empty(review.Problems);
        Assert.Equal(Urgency.Emergency, review.Proposal?.Urgency);
    }

    [Fact]
    public async Task A_decision_resumes_the_run_after_a_restart_without_calling_the_model_again()
    {
        await WorkflowAnswering(Proposal).StartAsync(Letter, "s1", Token);
        var restarted = new TriageWorkflow(
            new StubChatClient(() => throw new InvalidOperationException("Model called again")),
            _store
        );
        var decision = new ClinicianDecision(
            DecisionAction.Override,
            ProposalOutcome.Triage,
            Urgency.Urgent,
            "Seen by phone",
            "clinician",
            DateTimeOffset.UnixEpoch
        );

        Assert.Equal(decision, await restarted.DecideAsync("s1", decision, Token));
    }

    [Fact]
    public async Task An_invented_quote_goes_to_manual_review()
    {
        var invented = Proposal with { Citations = [new("letter", "pain for three weeks")] };

        var review = await WorkflowAnswering(invented).StartAsync(Letter, "s1", Token);

        Assert.Null(review.Proposal);
        Assert.Single(review.Problems);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"outcome":"Triage","urgency":"Whenever"}""")]
    public async Task An_unreadable_answer_goes_to_manual_review(string answer)
    {
        var review = await Workflow(() => answer).StartAsync(Letter, "s1", Token);

        Assert.Null(review.Proposal);
        Assert.NotEmpty(review.Problems);
    }

    [Fact]
    public async Task A_letter_without_text_goes_to_manual_review_without_asking_the_model()
    {
        var workflow = Workflow(() => throw new InvalidOperationException("Model called"));

        var review = await workflow.StartAsync(Letter with { Text = " \n" }, "s1", Token);

        Assert.Null(review.Proposal);
        Assert.Contains(
            "no readable text",
            Assert.Single(review.Problems),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task A_model_failure_is_reported_and_not_turned_into_a_review() =>
        await Assert.ThrowsAnyAsync<Exception>(() =>
            Workflow(() => throw new HttpRequestException("down")).StartAsync(Letter, "s1", Token)
        );

    private TriageWorkflow WorkflowAnswering(TriageProposal proposal) =>
        Workflow(() => JsonSerializer.Serialize(proposal, JsonSerializerOptions.Web));

    private TriageWorkflow Workflow(Func<string> answer) =>
        new(
            new StubChatClient(() =>
                new ChatResponse(new ChatMessage(ChatRole.Assistant, answer()))
            ),
            _store
        );

    private sealed class InMemoryStore : JsonCheckpointStore
    {
        private readonly List<(CheckpointInfo Info, JsonElement Value)> _items = [];

        public override ValueTask<CheckpointInfo> CreateCheckpointAsync(
            string sessionId,
            JsonElement value,
            CheckpointInfo? parent = null
        )
        {
            var info = new CheckpointInfo(sessionId, Guid.NewGuid().ToString("N"));
            _items.Add((info, value.Clone()));
            return ValueTask.FromResult(info);
        }

        public override ValueTask<JsonElement> RetrieveCheckpointAsync(
            string sessionId,
            CheckpointInfo key
        ) =>
            ValueTask.FromResult(_items.Single(i => i.Info.CheckpointId == key.CheckpointId).Value);

        public override ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(
            string sessionId,
            CheckpointInfo? withParent = null
        ) =>
            ValueTask.FromResult(
                _items.Where(i => i.Info.SessionId == sessionId).Select(i => i.Info)
            );
    }
}
