using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Extensions.Options;
using Triage.Api.Features.Triage.Agent;
using Triage.Api.Persistence;
using Triage.Core.Ai;
using Triage.Core.Workflow;

namespace Triage.Api.Features.Triage;

public sealed class ClinicalMcpOptions
{
    public Uri? Url { get; set; }
}

public static class TriageSetup
{
    private const string GroqKey = "Groq:ApiKey";

    /// <summary>The agent, the services it uses, and the background worker that runs it.</summary>
    public static IServiceCollection AddTriage(this IServiceCollection services)
    {
        services
            .AddOptions<AiOptions>()
            .BindConfiguration("Ai")
            .Validate(o => Enum.IsDefined(o.Provider), "Ai:Provider is not a known provider.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Model), "Ai:Model is not set.")
            .Validate<IConfiguration>(
                (o, configuration) =>
                    o.Provider != AiProvider.Groq
                    || !string.IsNullOrWhiteSpace(configuration[GroqKey]),
                $"The Groq provider needs the setting {GroqKey}. See the README, or use the Replay provider."
            )
            .ValidateOnStart();
        services.AddSingleton(provider =>
            ChatClientFactory.Create(
                provider.GetRequiredService<IOptions<AiOptions>>().Value,
                provider.GetRequiredService<IConfiguration>()[GroqKey],
                Path.Combine(AppContext.BaseDirectory, "recordings")
            )
        );

        services
            .AddOptions<ClinicalMcpOptions>()
            .BindConfiguration("ClinicalMcp")
            .Validate(
                o => o.Url is { IsAbsoluteUri: true },
                "ClinicalMcp:Url is not a full address."
            )
            .ValidateOnStart();
        services.AddHttpClient(McpClinicalToolsProvider.HttpClientName, (provider, client) =>
            client.BaseAddress = provider
                .GetRequiredService<IOptions<ClinicalMcpOptions>>()
                .Value.Url
        );
        services.AddSingleton<IClinicalToolsProvider, McpClinicalToolsProvider>();

        services.AddSingleton<JsonCheckpointStore, PostgresCheckpointStore>();
        services.AddSingleton<TriageWorkflow>();
        services.AddSingleton<TriageQueue>();
        services.AddScoped<TriageService>();
        services.AddHostedService<TriageWorker>();
        return services;
    }
}
