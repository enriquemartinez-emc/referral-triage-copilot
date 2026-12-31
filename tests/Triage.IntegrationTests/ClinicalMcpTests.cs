using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Triage.ClinicalMcp;
using Triage.Core.Data;

namespace Triage.IntegrationTests;

public sealed class ClinicalMcpTests : IDisposable
{
    private readonly WebApplicationFactory<ClinicalTools> _server;

    public ClinicalMcpTests(PostgresServer postgres)
    {
        _server = new WebApplicationFactory<ClinicalTools>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:triage", postgres.ExistingDatabase)
        );
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _server.Dispose();

    [Fact]
    public async Task Every_tool_is_read_only_and_none_lets_the_model_choose_a_patient()
    {
        await using var client = await ConnectAsync("DEMO-003");

        var tools = await client.ListToolsAsync(cancellationToken: Token);

        Assert.Equal(
            ["get_medications", "get_patient_summary", "get_recent_results", "search_guidelines"],
            tools.Select(t => t.Name).Order()
        );
        Assert.All(tools, tool =>
        {
            Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
            Assert.DoesNotContain(
                "patient",
                tool.JsonSchema.GetRawText(),
                StringComparison.OrdinalIgnoreCase
            );
        });
    }

    [Fact]
    public async Task Each_address_returns_only_its_own_patient()
    {
        await using var first = await ConnectAsync("DEMO-003");
        await using var second = await ConnectAsync("DEMO-007");

        Assert.Contains(
            "Apixaban",
            await CallAsync(first, "get_medications"),
            StringComparison.Ordinal
        );
        Assert.Contains(
            "Tamoxifen",
            await CallAsync(second, "get_medications"),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task A_patient_named_in_the_arguments_is_ignored()
    {
        await using var client = await ConnectAsync("DEMO-003");
        var arguments = new Dictionary<string, object?> { ["patientId"] = "DEMO-007" };

        var result = await client.CallToolAsync(
            "get_medications",
            arguments,
            cancellationToken: Token
        );

        Assert.DoesNotContain("Tamoxifen", Text(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_search_finds_the_expected_guideline_for_every_letter()
    {
        await using var client = await ConnectAsync("DEMO-001");
        var data = SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data"));
        using var cases = JsonDocument.Parse(
            await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "evals", "cases.json"),
                Token
            )
        );

        foreach (var item in cases.RootElement.EnumerateArray())
        {
            // The other cases are not demo letters. The eval runner covers them.
            if (!data.Letters.ContainsKey(item.GetProperty("letterId").GetString()!))
            {
                continue;
            }

            // Only the subject line, which is harder than searching with the whole letter.
            var subject = data.Letters[item.GetProperty("letterId").GetString()!].Subject;
            var arguments = new Dictionary<string, object?> { ["query"] = subject };

            var found = Text(
                await client.CallToolAsync("search_guidelines", arguments, cancellationToken: Token)
            );

            Assert.Contains(
                $"<guideline id=\"{item.GetProperty("relevantGuideline").GetString()}\">",
                found,
                StringComparison.Ordinal
            );
        }
    }

    [Fact]
    public async Task An_empty_search_explains_what_to_do()
    {
        await using var client = await ConnectAsync("DEMO-001");
        var arguments = new Dictionary<string, object?> { ["query"] = " " };

        var result = await client.CallToolAsync(
            "search_guidelines",
            arguments,
            cancellationToken: Token
        );

        Assert.StartsWith("Describe the symptoms", Text(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_patient_is_refused()
    {
        var response = await _server
            .CreateClient()
            .PostAsync("/patients/DEMO-999/mcp", JsonContent.Create(new { }), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<McpClient> ConnectAsync(string patientId)
    {
        var http = _server.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, $"/patients/{patientId}/mcp"),
            },
            http,
            ownsHttpClient: true
        );
        return await McpClient.CreateAsync(transport, cancellationToken: Token);
    }

    private static async Task<string> CallAsync(McpClient client, string tool) =>
        Text(await client.CallToolAsync(tool, cancellationToken: Token));

    private static string Text(CallToolResult result) =>
        string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
}
