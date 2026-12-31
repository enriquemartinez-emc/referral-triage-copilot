using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Triage.Agent;

/// <summary>Looks things up through the clinical MCP server, at the address of one patient.</summary>
public sealed class McpClinicalToolsProvider(IHttpClientFactory http) : IClinicalToolsProvider
{
    public const string HttpClientName = "clinical-mcp";

    public async Task<IClinicalTools> OpenAsync(
        string patientId,
        CancellationToken cancellationToken
    )
    {
        var httpClient = http.CreateClient(HttpClientName);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(
                    httpClient.BaseAddress!,
                    $"/patients/{Uri.EscapeDataString(patientId)}/mcp"
                ),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            httpClient,
            ownsHttpClient: true
        );

        var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        try
        {
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
            return new McpClinicalTools(client, [.. tools]);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    private sealed class McpClinicalTools(
        McpClient client,
        IReadOnlyList<AIFunctionDeclaration> tools
    ) : IClinicalTools
    {
        public IReadOnlyList<AIFunctionDeclaration> Tools => tools;

        public async Task<string> CallAsync(
            string tool,
            IReadOnlyDictionary<string, object?> arguments,
            CancellationToken cancellationToken
        )
        {
            var result = await client.CallToolAsync(
                tool,
                arguments,
                cancellationToken: cancellationToken
            );

            return result.IsError is true
                ? throw new InvalidOperationException($"The lookup {tool} failed.")
                : string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        }

        public ValueTask DisposeAsync() => client.DisposeAsync();
    }
}
