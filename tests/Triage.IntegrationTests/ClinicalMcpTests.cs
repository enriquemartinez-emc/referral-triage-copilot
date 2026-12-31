using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Triage.ClinicalMcp;

namespace Triage.IntegrationTests;

public sealed class ClinicalMcpTests : IDisposable
{
    private readonly WebApplicationFactory<ClinicalTools> _server = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _server.Dispose();

    [Fact]
    public async Task Every_tool_is_read_only_and_takes_no_input()
    {
        await using var client = await ConnectAsync("DEMO-003");

        var tools = await client.ListToolsAsync(cancellationToken: Token);

        Assert.Equal(
            ["get_medications", "get_patient_summary", "get_recent_results"],
            tools.Select(t => t.Name).Order()
        );
        Assert.All(tools, tool =>
        {
            Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
            Assert.True(
                !tool.JsonSchema.TryGetProperty("properties", out var inputs)
                    || !inputs.EnumerateObject().Any()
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
