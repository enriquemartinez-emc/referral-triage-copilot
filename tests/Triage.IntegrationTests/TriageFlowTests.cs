using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Triage.Api.Features.Referrals;
using Triage.Api.Features.Triage;
using Triage.Api.Persistence;
using Triage.Core.Domain;
using Triage.Core.Workflow;
using DecisionRequest = Triage.Api.Features.Triage.DecisionRequest;

namespace Triage.IntegrationTests;

/// <summary>The whole flow with a scripted model, so the results do not depend on a real one.</summary>
public sealed class TriageFlowTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Url = "/api/referrals/R-001";

    private static readonly DecisionRequest Approve = new(DecisionAction.Approve, null, null, null);

    private readonly string _database = postgres.NewDatabase();
    private TriageApp _app = null!;
    private HttpClient _client = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _app = new TriageApp(postgres, _database, new ScriptedModel("have an ECG machine"));
        _client = _app.CreateClient();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_proposal_waits_for_approval_even_across_a_restart()
    {
        var stream = await StartAndWaitAsync();
        Assert.Contains("Processing", stream, StringComparison.Ordinal);
        Assert.Contains("AwaitingDecision", stream, StringComparison.Ordinal);
        await _app.DisposeAsync();

        await using var restarted = new TriageApp(postgres, _database, new ScriptedModel(null));
        var client = restarted.CreateClient();
        Assert.Equal(ReferralStatus.AwaitingDecision, (await GetAsync(client)).Summary.Status);

        var response = await client.PostAsJsonAsync(
            $"{Url}/decision",
            Approve,
            TriageApp.Json,
            Token
        );

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var decided = await GetAsync(client);
        Assert.Equal(ReferralStatus.Decided, decided.Summary.Status);
        Assert.Equal(Urgency.Emergency, decided.Decision?.Urgency);
    }

    [Fact]
    public async Task Lookups_reach_the_clinical_server_and_quotes_from_them_are_located()
    {
        await StartAndWaitAsync();

        var referral = await GetAsync(_client);

        var investigation = referral.Review!.Investigation;
        Assert.Equal(2, investigation.Lookups.Count);
        Assert.All(investigation.Lookups, l => Assert.True(l.Succeeded));
        Assert.Equal(3, investigation.Sources.Count);
        Assert.Equal(["letter", "patient_record"], referral.Citations.Select(c => c.SourceId));
    }

    [Fact]
    public async Task The_history_keeps_every_step_and_cannot_be_changed()
    {
        using var metrics = new MetricLog();
        await StartAndWaitAsync();
        await PostAsync("decision", Approve);

        var history = await _client.GetFromJsonAsync<List<HistoryEntry>>(
            $"{Url}/history",
            TriageApp.Json,
            Token
        );

        Assert.Equal(
            [ReferralStatus.Processing, ReferralStatus.AwaitingDecision, ReferralStatus.Decided],
            history!.Select(h => h.Status)
        );
        Assert.Equal(Urgency.Emergency, history![1].Proposed?.Urgency);
        Assert.NotEmpty(history[1].RedFlags);
        Assert.Equal(DecisionAction.Approve, history[2].Decision?.Action);

        Assert.Contains("triage.proposals False", metrics.Seen);
        Assert.Contains("triage.decisions approved", metrics.Seen);

        await using var connection = new NpgsqlConnection(_database);
        await connection.OpenAsync(Token);
        foreach (
            var sql in new[]
            {
                """UPDATE "Events" SET "Error" = 'x'""",
                """DELETE FROM "Events" """,
                """TRUNCATE "Events" """,
                """DELETE FROM "Referrals" WHERE "Id" = 'R-001' """,
            }
        )
        {
            await using var command = new NpgsqlCommand(sql, connection);
            var refused = await Assert.ThrowsAsync<PostgresException>(() =>
                command.ExecuteNonQueryAsync(Token)
            );
            Assert.Contains("cannot be changed", refused.MessageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Work_can_only_start_once_and_be_decided_once()
    {
        await StartAndWaitAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync("triage", null)).StatusCode);

        var results = await Task.WhenAll(
            PostAsync("decision", Approve),
            PostAsync("decision", Approve)
        );

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
            results.Select(r => r.StatusCode).Order()
        );
    }

    [Fact]
    public async Task An_override_needs_a_reason()
    {
        await StartAndWaitAsync();
        var request = new DecisionRequest(
            DecisionAction.Override,
            ProposalOutcome.Triage,
            Urgency.Urgent,
            " "
        );

        var refused = await PostAsync("decision", request);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains(
            "Give a reason",
            await refused.Content.ReadAsStringAsync(Token),
            StringComparison.Ordinal
        );
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await PostAsync("decision", request with { Reason = "Seen by phone" })).StatusCode
        );
    }

    [Fact]
    public async Task A_model_failure_can_be_retried_or_decided_without_the_model()
    {
        using var metrics = new MetricLog();
        await using var broken = new TriageApp(
            postgres,
            postgres.NewDatabase(),
            new ScriptedModel(null)
        );
        var client = broken.CreateClient();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var start = await client.PostAsync($"{Url}/triage", null, Token);
            Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
            await WaitForAsync(client, ReferralStatus.Failed);
        }

        // The red-flag rules do not need the model.
        var referral = await GetAsync(client);
        Assert.Contains(referral.Review!.RedFlags, f => f.Guideline == "chest-pain");
        Assert.Equal(Urgency.Emergency, referral.Summary.Urgency);
        Assert.Null(referral.Review.Proposal);

        // A retry does not erase the earlier failure.
        var history = await client.GetFromJsonAsync<List<HistoryEntry>>(
            $"{Url}/history",
            TriageApp.Json,
            Token
        );
        Assert.Equal(2, history!.Count(h => h.Error == nameof(HttpRequestException)));

        // The clinician can decide without the model, but there is nothing to approve.
        var approval = await client.PostAsJsonAsync(
            $"{Url}/decision",
            Approve,
            TriageApp.Json,
            Token
        );
        Assert.Equal(HttpStatusCode.Conflict, approval.StatusCode);
        var own = new DecisionRequest(
            DecisionAction.Override,
            ProposalOutcome.Triage,
            Urgency.Urgent,
            "Seen by phone"
        );
        var decision = await client.PostAsJsonAsync($"{Url}/decision", own, TriageApp.Json, Token);
        Assert.Equal(HttpStatusCode.NoContent, decision.StatusCode);
        var decided = (await GetAsync(client)).Summary;
        Assert.Equal((ReferralStatus.Decided, Urgency.Urgent), (decided.Status, decided.Urgency));
        Assert.Contains("triage.failures", metrics.Seen);
        Assert.Contains("triage.decisions without_proposal", metrics.Seen);
    }

    /// <summary>The frontend reads these names. A change here is a change to the public API.</summary>
    [Fact]
    public async Task The_review_keeps_its_published_shape()
    {
        await StartAndWaitAsync();

        using var body = JsonDocument.Parse(await _client.GetStringAsync(Url, Token));

        var review = body.RootElement.GetProperty("review");
        Assert.Equal(
            ["proposal", "problems", "redFlags", "raisedFrom", "steps", "investigation"],
            Names(review)
        );
        Assert.Equal(
            ["outcome", "urgency", "specialty", "rationale", "missingInformation"],
            Names(review.GetProperty("proposal"))
        );
        Assert.Equal(
            ["kind", "durationMs", "modelCalls", "tokens", "replayed"],
            Names(review.GetProperty("steps")[0])
        );
        Assert.Equal(
            ["title", "query", "succeeded", "sourceIds", "durationMs"],
            Names(review.GetProperty("investigation").GetProperty("lookups")[0])
        );

        static IEnumerable<string> Names(JsonElement element) =>
            element.EnumerateObject().Select(p => p.Name);
    }

    [Fact]
    public async Task An_unknown_referral_cannot_be_started_or_decided()
    {
        foreach (var action in new[] { "triage", "decision" })
        {
            var response = await _client.PostAsJsonAsync(
                $"/api/referrals/R-999/{action}",
                Approve,
                TriageApp.Json,
                Token
            );
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task A_decision_before_a_proposal_is_refused() =>
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync("decision", Approve)).StatusCode);

    private async Task<string> StartAndWaitAsync()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await PostAsync("triage", null)).StatusCode);
        // The stream closes by itself once the clinician is needed.
        return await _client.GetStringAsync($"{Url}/events", Token);
    }

    private static async Task WaitForAsync(HttpClient client, ReferralStatus status)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while ((await GetAsync(client)).Summary.Status != status)
        {
            await Task.Delay(50, timeout.Token);
        }
    }

    private Task<HttpResponseMessage> PostAsync(string action, object? body) =>
        _client.PostAsJsonAsync($"{Url}/{action}", body, TriageApp.Json, Token);

    private static async Task<ReferralDetail> GetAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<ReferralDetail>(Url, TriageApp.Json, Token))!;
}
