using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Triage.Api;

namespace Triage.IntegrationTests;

public class ReferralEndpointsTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_referrals_newest_first()
    {
        var referrals = await _client.GetFromJsonAsync<List<ReferralSummary>>(
            "/api/referrals",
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
            Token
        );

        Assert.NotNull(referral);
        Assert.Equal("Astrid Fjellheim", referral.Summary.PatientName);
        Assert.Contains("chest tightness", referral.LetterText, StringComparison.Ordinal);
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
