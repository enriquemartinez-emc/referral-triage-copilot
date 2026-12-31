using System.Net;
using System.Net.Http.Json;
using Triage.Api;

namespace Triage.IntegrationTests;

public sealed class ReferralEndpointsTests : IDisposable
{
    private readonly PostgresServer _servers;
    private readonly string _database;
    private readonly TriageApp _app;
    private readonly HttpClient _client;

    public ReferralEndpointsTests(PostgresServer postgres)
    {
        _servers = postgres;
        _database = postgres.NewDatabase();
        _app = new TriageApp(_servers, _database);
        _client = _app.CreateClient();
    }

    public void Dispose() => _app.Dispose();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_referrals_newest_first()
    {
        var referrals = await _client.GetFromJsonAsync<List<ReferralSummary>>(
            "/api/referrals",
            TriageApp.Json,
            Token
        );

        Assert.NotNull(referrals);
        Assert.Equal(12, referrals.Count);
        Assert.Equal(referrals.OrderByDescending(r => r.ReceivedAt), referrals);
    }

    [Fact]
    public async Task Returns_the_letter_with_its_patient()
    {
        var referral = await _client.GetFromJsonAsync<ReferralDetail>(
            "/api/referrals/R-001",
            TriageApp.Json,
            Token
        );

        Assert.NotNull(referral);
        Assert.Equal("Astrid Fjellheim", referral.Summary.PatientName);
        Assert.Contains("chest tightness", referral.LetterText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Restarting_keeps_one_copy_of_each_letter()
    {
        await using var restarted = new TriageApp(_servers, _database);

        var referrals = await restarted
            .CreateClient()
            .GetFromJsonAsync<List<ReferralSummary>>("/api/referrals", TriageApp.Json, Token);

        Assert.Equal(12, referrals!.Count);
    }

    [Theory]
    [InlineData("/api/referrals/R-999")]
    [InlineData("/api/does-not-exist")]
    public async Task Unknown_api_paths_return_404(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(path, Token)).StatusCode);

    [Theory]
    [InlineData("/health")]
    [InlineData("/alive")]
    public async Task Health_endpoints_respond(string path) =>
        Assert.Equal("Healthy", await _client.GetStringAsync(path, Token));

    [Fact]
    public async Task The_api_does_not_expose_expected_eval_answers()
    {
        var body = await _client.GetStringAsync("/api/referrals/R-001", Token);

        Assert.DoesNotContain("expected", body, StringComparison.OrdinalIgnoreCase);
    }
}
