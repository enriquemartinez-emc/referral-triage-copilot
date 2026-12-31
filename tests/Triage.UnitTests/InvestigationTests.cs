using System.Text.Json;
using Microsoft.Extensions.AI;
using Triage.Core.Ai;
using Triage.Core.Domain;
using Triage.Core.Safety;
using Triage.Core.Workflow;

namespace Triage.UnitTests;

public sealed class InvestigationTests : IDisposable
{
    private const string Medicines = "Apixaban, 5 mg twice daily, started 2025-02-10";

    private const string Guidelines = """
        <guideline id="bowel-symptoms">
        # Bowel symptoms

        - Black stools in a person taking an anticoagulant.
        </guideline>

        <guideline id="back-pain">
        # Back pain

        - Weakness in both legs.
        </guideline>
        """;

    private static readonly ReferralLetter Letter = new(
        "R-1",
        "P-1",
        "Subject",
        "Sender",
        DateTimeOffset.UnixEpoch,
        "He has had black stools since Monday."
    );

    private static readonly Citation LetterQuote = new("letter", "black stools since Monday");

    private readonly string _directory = Directory.CreateTempSubdirectory("recordings").FullName;

    private static TriageRequest Request(ReferralLetter letter) =>
        new(letter, new PatientIdentity("P-1", "Ada Moss", new DateOnly(1950, 2, 1)));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task The_proposal_can_quote_the_letter_the_record_and_a_guideline()
    {
        var tools = Answering();
        var model = Model(
            [
                [Call("get_patient_record"), Search("black stools")],
            ],
            LetterQuote,
            new("patient_record", "Apixaban, 5 mg"),
            new("bowel-symptoms", "Black stools in a person taking an anticoagulant")
        );

        var review = await RunAsync(model, tools);

        Assert.Empty(review.Problems);
        Assert.Equal(3, review.Proposal?.Citations.Count);
        Assert.Equal(["P-1"], tools.OpenedFor);
        Assert.False(review.Investigation.LimitReached);
        Assert.Equal(
            [("Patient record", null), ("Guideline search", "black stools")],
            review.Investigation.Lookups.Select(l => (l.Title, l.Query))
        );
        Assert.Equal(
            ["Patient record", "Guideline: Bowel symptoms", "Guideline: Back pain"],
            review.Investigation.Sources.Select(s => s.Title)
        );
    }

    [Theory]
    [InlineData("letter", "Apixaban, 5 mg twice daily")]
    [InlineData("patient_record", "Apixaban, 10 mg twice daily")]
    [InlineData("back-pain", "Apixaban, 5 mg twice daily")]
    public async Task A_quote_must_be_in_the_source_it_names(string source, string quote)
    {
        var model = Model(
            [
                [Call("get_patient_record")],
            ],
            LetterQuote,
            new(source, quote)
        );

        var review = await RunAsync(model, Answering());

        Assert.Null(review.Proposal);
        Assert.StartsWith("Citation 2", Assert.Single(review.Problems), StringComparison.Ordinal);
        Assert.Single(review.Investigation.Lookups);
    }

    [Fact]
    public async Task Guidelines_that_do_not_fit_can_be_left_out_and_stay_visible()
    {
        var review = await RunAsync(
            Model(
                [
                    [Search("rash")],
                ],
                LetterQuote
            ),
            Answering()
        );

        Assert.NotNull(review.Proposal);
        Assert.Equal(["bowel-symptoms", "back-pain"], review.Investigation.Lookups[0].SourceIds);
    }

    [Fact]
    public async Task A_source_found_twice_is_given_once()
    {
        var model = Model(
            [
                [Search("a")],
                [Search("b"), Call("get_patient_record")],
            ],
            LetterQuote
        );

        var review = await RunAsync(model, Answering());

        Assert.Equal(3, review.Investigation.Lookups.Count);
        Assert.Equal(3, review.Investigation.Sources.Count);
    }

    [Fact]
    public async Task Too_many_lookups_in_one_turn_are_cut_off()
    {
        var tools = Answering();
        var calls = Enumerable.Range(0, 20).Select(_ => Call("get_patient_record")).ToArray();

        var review = await RunAsync(Model([calls], LetterQuote), tools);

        Assert.Equal(6, tools.Called.Count);
        Assert.True(review.Investigation.LimitReached);
        Assert.NotNull(review.Proposal);
    }

    [Fact]
    public async Task A_model_that_never_stops_is_cut_off_after_three_turns()
    {
        var turns = Enumerable.Repeat(new[] { Call("get_patient_record") }, 50).ToArray();
        var model = Model(turns, LetterQuote);

        var review = await RunAsync(model, Answering());

        Assert.Equal(4, model.Requests.Count);
        Assert.True(review.Investigation.LimitReached);
    }

    [Fact]
    public async Task A_failed_lookup_is_shown_and_the_model_is_told()
    {
        var model = Model(
            [
                [Call("get_patient_record")],
            ],
            LetterQuote
        );

        var review = await RunAsync(model, new StubClinicalTools());

        Assert.False(Assert.Single(review.Investigation.Lookups).Succeeded);
        Assert.Contains(
            "Failed lookups: Patient record",
            model.Requests[^1][^1].Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task A_slow_lookup_counts_as_failed()
    {
        var tools = new StubClinicalTools(
            async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return "";
            }
        );
        var limits = InvestigationLimits.Default with { PerLookup = TimeSpan.FromMilliseconds(20) };

        var review = await RunAsync(
            Model(
                [
                    [Call("get_patient_record")],
                ],
                LetterQuote
            ),
            tools,
            limits
        );

        Assert.False(Assert.Single(review.Investigation.Lookups).Succeeded);
    }

    [Fact]
    public async Task An_investigation_that_takes_too_long_fails_and_can_be_retried()
    {
        var tools = new StubClinicalTools(
            async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return "";
            }
        );
        var limits = InvestigationLimits.Default with { Total = TimeSpan.FromMilliseconds(50) };

        await Assert.ThrowsAsync<TimeoutException>(() =>
            RunAsync(
                Model(
                    [
                        [Call("get_patient_record")],
                    ],
                    LetterQuote
                ),
                tools,
                limits
            )
        );
    }

    [Fact]
    public async Task Only_known_tools_are_offered_or_run()
    {
        var offered = new List<string>();
        var tools = Answering();
        var scripted = Model(
            [
                [Call("delete_patient")],
            ],
            LetterQuote
        );
        var model = new StubChatClient(options =>
        {
            offered.AddRange(options?.Tools?.Select(t => t.Name) ?? []);
            return scripted.GetResponseAsync([], options, Token).Result;
        });

        var review = await RunAsync(model, tools);

        Assert.DoesNotContain("delete_patient", offered);
        Assert.Equal(2, offered.Distinct().Count());
        Assert.DoesNotContain("delete_patient", tools.Called);
        Assert.False(Assert.Single(review.Investigation.Lookups).Succeeded);
    }

    [Fact]
    public async Task The_medicines_are_checked_even_when_the_model_did_not_look()
    {
        var review = await RunAsync(Model([], LetterQuote), Answering());

        Assert.Empty(review.Investigation.Lookups);
        Assert.Contains(Medicines, Assert.Single(review.RedFlags).Evidence);
    }

    [Fact]
    public async Task The_model_never_sees_the_patients_name_but_the_clinician_does()
    {
        var letter = Letter with
        {
            Text = "Ada Moss, born 01/02/1950, has black stools. Call Mrs Moss on 01632 960 123.",
        };
        var tools = Answering();
        var model = Model(
            [
                [Search("Ada Moss black stools")],
            ],
            new Citation("letter", "[NAME], born [DATE OF BIRTH], has black stools")
        );

        var review = await new TriageWorkflow(model, tools, new InMemoryStore()).StartAsync(
            Request(letter),
            "s1",
            Token
        );

        // Everything sent to the model, except its own earlier words.
        var sent = JsonSerializer.Serialize(
            model.Requests.SelectMany(r => r).Where(m => m.Role != ChatRole.Assistant),
            AIJsonUtilities.DefaultOptions
        );
        Assert.Contains("black stools", sent, StringComparison.Ordinal);
        Assert.All(["Ada", "Moss", "1950", "960"], secret =>
            Assert.DoesNotContain(secret, sent, StringComparison.Ordinal)
        );
        Assert.Equal("[NAME] black stools", review.Investigation.Lookups[0].Query);
        Assert.Equal(
            "Ada Moss, born 01/02/1950, has black stools",
            Assert.Single(review.Proposal!.Citations).Quote
        );
    }

    [Fact]
    public async Task A_recorded_investigation_can_be_replayed_from_start_to_finish()
    {
        var model = Model(
            [
                [Call("get_patient_record"), Search("black stools")],
                [Search("anticoagulant")],
            ],
            LetterQuote
        );
        using var recorder = new RecordingChatClient(model, _directory);
        var live = await RunAsync(recorder, Answering());

        using var replay = new ReplayChatClient(_directory);
        var replayed = await RunAsync(replay, Answering());

        Assert.Equal(4, Directory.GetFiles(_directory).Length);
        Assert.Equal(
            JsonSerializer.Serialize(WithoutTimes(live), JsonSerializerOptions.Web),
            JsonSerializer.Serialize(WithoutTimes(replayed), JsonSerializerOptions.Web)
        );
        Assert.All(live.Steps, s => Assert.False(s.Replayed));
        Assert.Equal([true, true, false], replayed.Steps.Select(s => s.Replayed));

        static TriageReview WithoutTimes(TriageReview review) =>
            review with
            {
                Steps = [],
                Investigation = review.Investigation with
                {
                    Lookups =
                    [
                        .. review.Investigation.Lookups.Select(l => l with { DurationMs = null }),
                    ],
                },
            };
    }

    [Fact]
    public async Task Each_step_reports_its_time_calls_and_tokens()
    {
        var scripted = Model(
            [
                [Call("get_patient_record")],
            ],
            LetterQuote
        );
        var model = new StubChatClient(options =>
        {
            var response = scripted.GetResponseAsync([], options, Token).Result;
            response.Usage = new UsageDetails { TotalTokenCount = 100 };
            return response;
        });
        var tools = new StubClinicalTools(
            async (_, token) =>
            {
                await Task.Delay(50, token);
                return Medicines;
            }
        );

        var review = await RunAsync(model, tools);

        Assert.Equal(
            [
                (TriageStepKind.LookUp, 2, 200L),
                (TriageStepKind.Propose, 1, 100L),
                (TriageStepKind.Check, 0, 0L),
            ],
            review.Steps.Select(s => (s.Kind, s.ModelCalls, s.Tokens ?? -1))
        );
        // Timers may fire slightly early, so this leaves some room.
        var lookup = Assert.Single(review.Investigation.Lookups);
        Assert.InRange(lookup.DurationMs ?? 0, 30, review.Steps[0].DurationMs);
    }

    [Fact]
    public async Task Tokens_are_unknown_when_the_provider_does_not_report_them()
    {
        var review = await RunAsync(Model([], LetterQuote), Answering());

        Assert.Null(review.Steps[0].Tokens);
    }

    [Fact]
    public void Reviews_saved_before_lookups_existed_can_still_be_read()
    {
        var review = JsonSerializer.Deserialize<TriageReview>(
            """{"proposal":null,"problems":["x"]}""",
            JsonSerializerOptions.Web
        );

        Assert.Empty(review!.Investigation.Lookups);
        Assert.Empty(review.Steps);
    }

    private static Task<TriageReview> RunAsync(
        IChatClient model,
        StubClinicalTools tools,
        InvestigationLimits? limits = null
    ) =>
        new TriageWorkflow(model, tools, new InMemoryStore(), limits).StartAsync(
            Request(Letter),
            "s1",
            Token
        );

    private static StubClinicalTools Answering() =>
        new((tool, _) => Task.FromResult(tool == "search_guidelines" ? Guidelines : Medicines));

    /// <summary>Asks for one group of lookups per turn, then says it is done, then proposes.</summary>
    private static StubChatClient Model(FunctionCallContent[][] turns, params Citation[] citations)
    {
        var turn = 0;
        return new StubChatClient(options =>
        {
            if (options?.Tools is null)
            {
                var proposal = new TriageProposal(
                    ProposalOutcome.Triage,
                    Urgency.Emergency,
                    "Gastroenterology",
                    "Scripted.",
                    [],
                    citations
                );
                return Reply(
                    new TextContent(JsonSerializer.Serialize(proposal, JsonSerializerOptions.Web))
                );
            }

            return turn < turns.Length ? Reply([.. turns[turn++]]) : Reply(new TextContent("Done"));
        });
    }

    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    private static FunctionCallContent Call(string tool) =>
        new($"call-{tool}", tool, new Dictionary<string, object?>());

    private static FunctionCallContent Search(string query) =>
        new(
            "call-search",
            "search_guidelines",
            new Dictionary<string, object?> { ["query"] = query }
        );
}
