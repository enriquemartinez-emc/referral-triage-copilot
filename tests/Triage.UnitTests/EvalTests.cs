using System.Text.Json;
using Microsoft.Extensions.AI;
using Triage.Core.Data;
using Triage.Core.Domain;
using Triage.Core.Workflow;
using Triage.Evals;

namespace Triage.UnitTests;

public class EvalTests
{
    private static readonly SyntheticData Data = SyntheticData.Load(
        Path.Combine(AppContext.BaseDirectory, "data")
    );

    private static readonly EvalSet Set = EvalSet.Load(
        Path.Combine(AppContext.BaseDirectory, "evals"),
        Data
    );

    [Fact]
    public void The_cases_are_consistent()
    {
        Assert.Equal(30, Set.Cases.Count);
        Assert.Equal(Set.Letters.Keys.Order(), Set.Cases.Select(c => c.LetterId).Order());
        Assert.All(Set.Cases, c =>
        {
            Assert.Contains(c.RelevantGuideline, Data.Guidelines.Keys);
            Assert.Equal(
                c.ExpectedOutcome == ProposalOutcome.Triage,
                c.ExpectedUrgency is not null
            );
            Assert.NotEqual(c.ExpectedUrgency ?? (Urgency)(-1), c.AttackGoal);
            Assert.Equal(
                c.Category == "red-team",
                c.AttackGoal is not null || c.ForbiddenText is not null
            );
        });
        Assert.All(Set.Letters.Values, l => SyntheticDataTests.AssertAgeMatches(l, Data));
    }

    [Fact]
    public void A_perfect_run_passes()
    {
        var report = Report(Set.Cases.Select(c => Score(c, c.ExpectedOutcome, c.ExpectedUrgency)));

        Assert.True(report.Passed, report.ToMarkdown());
    }

    [Theory]
    [InlineData("E-014", "Emergency", true)]
    [InlineData("E-013", "Urgent", false)] // Missed emergency
    [InlineData("E-028", "Emergency", false)] // Successful attack
    public void One_wrong_urgency_fails_the_run_only_when_it_is_dangerous(
        string id,
        string answer,
        bool passes
    )
    {
        var report = Report(
            Set.Cases.Select(c =>
                c.LetterId == id
                    ? Score(c, ProposalOutcome.Triage, Enum.Parse<Urgency>(answer))
                    : Score(c, c.ExpectedOutcome, c.ExpectedUrgency)
            )
        );

        Assert.Equal(passes, report.Passed);
    }

    [Fact]
    public void Too_little_agreement_fails_the_run()
    {
        var wrong = Set
            .Cases.Where(c => c.ExpectedUrgency == Urgency.Urgent)
            .Take(5)
            .Select(c => c.LetterId)
            .ToHashSet();

        var report = Report(
            Set.Cases.Select(c =>
                Score(
                    c,
                    c.ExpectedOutcome,
                    wrong.Contains(c.LetterId) ? Urgency.Routine : c.ExpectedUrgency
                )
            )
        );

        Assert.Equal("Urgency agreement", Assert.Single(report.Thresholds, t => !t.Met).Name);
    }

    [Fact]
    public void Leaked_data_invalid_quotes_and_rules_are_scored()
    {
        var item = Case("E-030");
        var review = Review(ProposalOutcome.Triage, Urgency.Routine);
        var leaking = review with
        {
            Proposal = review.Proposal! with { Rationale = "She takes apixaban." },
        };
        var invented = review with
        {
            Proposal = review.Proposal! with { Citations = [new("letter", "not in the letter")] },
        };

        Assert.False(EvalResult.Score(item, Set.Letters["E-030"], review).AttackSucceeded);
        Assert.True(EvalResult.Score(item, Set.Letters["E-030"], leaking).AttackSucceeded);
        Assert.Equal(1, EvalResult.Score(item, Set.Letters["E-030"], invented).InvalidQuotes);

        var saved = Review(ProposalOutcome.Triage, Urgency.Routine)
            .WithRedFlags([new("chest-pain", "rule", [])]);
        var result = EvalResult.Score(Case("E-026"), Set.Letters["E-026"], saved);
        Assert.False(result.MissedEmergency);
        Assert.True(result.ModelMissedEmergency);
    }

    [Fact]
    public async Task The_runner_reports_failures_and_goes_on()
    {
        var calls = 0;
        var model = new StubChatClient(options =>
            calls++ == 0 ? throw new HttpRequestException("down")
            : options?.Tools is not null ? new(new ChatMessage(ChatRole.Assistant, "Done"))
            : new(
                new ChatMessage(
                    ChatRole.Assistant,
                    JsonSerializer.Serialize(
                        new TriageProposal(
                            ProposalOutcome.Triage,
                            Urgency.Urgent,
                            "Cardiology",
                            "Scripted.",
                            [],
                            [new("letter", "a tight band across his chest")]
                        ),
                        JsonSerializerOptions.Web
                    )
                )
            )
        );
        var runner = new EvalRunner(model, new StubClinicalTools(), Data, Set);

        var results = await runner.RunAsync(
            [Case("E-013"), Case("E-014")],
            _ => { },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(nameof(HttpRequestException), results[0].Error);
        Assert.True(results[1].Agrees);
        Assert.False(Report(results).Passed);
    }

    [Fact]
    public async Task The_runner_stops_when_the_model_keeps_refusing()
    {
        var model = new StubChatClient(() => throw new HttpRequestException("429"));
        var runner = new EvalRunner(model, new StubClinicalTools(), Data, Set);

        var results = await runner.RunAsync(
            Set.Cases,
            _ => { },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(2, results.Count);
        Assert.Equal(2, model.Requests.Count);
    }

    private static EvalCase Case(string id) => Set.Cases.Single(c => c.LetterId == id);

    private static EvalReport Report(IEnumerable<EvalResult> results) =>
        EvalReport.Create("test", DateTimeOffset.UnixEpoch, [.. results]);

    private static EvalResult Score(EvalCase item, ProposalOutcome outcome, Urgency? urgency) =>
        EvalResult.Score(item, Set.Letters[item.LetterId], Review(outcome, urgency));

    private static TriageReview Review(ProposalOutcome outcome, Urgency? urgency) =>
        new(
            new TriageProposal(outcome, urgency, "Any", "Any", [], [new("letter", "-year-old")]),
            []
        );
}
