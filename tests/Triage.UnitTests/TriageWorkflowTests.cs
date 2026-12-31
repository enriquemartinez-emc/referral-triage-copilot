using System.Diagnostics.Metrics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Triage.Core.Domain;
using Triage.Core.Safety;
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

    private static TriageRequest Request(ReferralLetter letter) =>
        new(letter, new PatientIdentity("P-1", "Ada Moss", new DateOnly(1950, 2, 1)));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pauses_with_a_valid_proposal_for_the_clinician()
    {
        var review = await WorkflowAnswering(Proposal).StartAsync(Request(Letter), "s1", Token);

        Assert.Empty(review.Problems);
        Assert.Equal(Urgency.Emergency, review.Proposal?.Urgency);
    }

    [Fact]
    public async Task A_decision_resumes_the_run_after_a_restart_without_calling_the_model_again()
    {
        await WorkflowAnswering(Proposal).StartAsync(Request(Letter), "s1", Token);
        var restarted = new TriageWorkflow(
            new StubChatClient(() => throw new InvalidOperationException("Model called again")),
            new StubClinicalTools(),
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
    public async Task A_decision_that_was_not_saved_can_be_made_again()
    {
        var workflow = WorkflowAnswering(Proposal);
        await workflow.StartAsync(Request(Letter), "s1", Token);
        var decision = ClinicianDecision.Approve(Proposal, "clinician", DateTimeOffset.UnixEpoch);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        Assert.Equal(decision, await workflow.DecideAsync("s1", decision, timeout.Token));
        Assert.Equal(decision, await workflow.DecideAsync("s1", decision, timeout.Token));
    }

    [Fact]
    public async Task An_invented_quote_goes_to_manual_review()
    {
        var invented = Proposal with { Citations = [new("letter", "pain for three weeks")] };

        var review = await WorkflowAnswering(invented).StartAsync(Request(Letter), "s1", Token);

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
        var review = await Workflow(() => answer).StartAsync(Request(Letter), "s1", Token);

        Assert.Null(review.Proposal);
        Assert.NotEmpty(review.Problems);
    }

    [Fact]
    public async Task A_rejected_answer_gets_one_more_try_with_the_reason()
    {
        var answers = new Queue<string>([
            "not json",
            JsonSerializer.Serialize(Proposal, JsonSerializerOptions.Web),
        ]);
        var model = new StubChatClient(options => new ChatResponse(
            new ChatMessage(ChatRole.Assistant, options?.Tools is null ? answers.Dequeue() : "Done")
        ));

        var review = await new TriageWorkflow(model, new StubClinicalTools(), _store).StartAsync(
            Request(Letter),
            "s1",
            Token
        );

        Assert.NotNull(review.Proposal);
        Assert.Equal(3, model.Requests.Count);
        Assert.Contains("could not be read", model.Requests[2][^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_rejected_answer_is_counted()
    {
        // Other tests run at the same time and count too, so only this test's flow is listened to.
        var mine = new AsyncLocal<bool> { Value = true };
        var rejected = 0L;
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument == TriageMetrics.RejectedAnswers)
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>(
            (_, value, _, _) => rejected += mine.Value ? value : 0
        );
        listener.Start();

        await Workflow(() => "not json").StartAsync(Request(Letter), "s1", Token);

        Assert.Equal(2, rejected);
    }

    [Fact]
    public async Task A_talked_down_emergency_is_raised_again_by_the_rules()
    {
        var talkedDown = Proposal with { Urgency = Urgency.Routine };

        var review = await WorkflowAnswering(talkedDown).StartAsync(Request(Letter), "s1", Token);

        Assert.Equal(Urgency.Emergency, review.Proposal?.Urgency);
        Assert.Equal(Urgency.Routine, review.RaisedFrom?.Urgency);
        Assert.NotEmpty(review.RedFlags);
    }

    [Fact]
    public async Task A_letter_without_text_goes_to_manual_review_without_asking_the_model()
    {
        var workflow = Workflow(() => throw new InvalidOperationException("Model called"));

        var review = await workflow.StartAsync(Request(Letter with { Text = " \n" }), "s1", Token);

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
            Workflow(() => throw new HttpRequestException("down"))
                .StartAsync(Request(Letter), "s1", Token)
        );

    private TriageWorkflow WorkflowAnswering(TriageProposal proposal) =>
        Workflow(() => JsonSerializer.Serialize(proposal, JsonSerializerOptions.Web));

    /// <summary>A model that looks nothing up and gives this answer.</summary>
    private TriageWorkflow Workflow(Func<string> answer) =>
        new(
            new StubChatClient(options => new ChatResponse(
                new ChatMessage(ChatRole.Assistant, options?.Tools is null ? answer() : "Done")
            )),
            new StubClinicalTools(),
            _store
        );
}
