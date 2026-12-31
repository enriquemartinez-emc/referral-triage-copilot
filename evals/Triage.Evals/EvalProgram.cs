using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Triage.Api.Features.Triage;
using Triage.Api.Features.Triage.Agent;
using Triage.Core.Ai;
using Triage.Core.Data;

namespace Triage.Evals;

internal static class EvalProgram
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    /// <summary>
    /// Run from the repository root while the app is running. Settings: <c>--Ai:Provider</c>,
    /// <c>--Ai:RecordTo</c>, <c>--ClinicalMcp:Url</c>, and <c>--Cases R-001,E-013</c> to run only some.
    /// </summary>
    /// <returns>0 when every release rule is met, otherwise 1.</returns>
    private static async Task<int> Main(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets("referral-triage-copilot-api")
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        var ai = configuration.GetSection("Ai").Get<AiOptions>() ?? new AiOptions();
        var data = SyntheticData.Load("data");
        var set = EvalSet.Load("evals", data);
        var only = configuration["Cases"]?.Split(',');
        var cases = set.Cases.Where(c => only is null || only.Contains(c.LetterId)).ToList();

        await using var services = new ServiceCollection()
            .AddHttpClient(McpClinicalToolsProvider.HttpClientName, client =>
                client.BaseAddress = new Uri(
                    configuration["ClinicalMcp:Url"] ?? "http://localhost:5190"
                )
            )
            .Services.BuildServiceProvider();
        using var model = ChatClientFactory.Create(ai, configuration["Groq:ApiKey"], "recordings");
        var runner = new EvalRunner(
            model,
            new McpClinicalToolsProvider(services.GetRequiredService<IHttpClientFactory>()),
            data,
            set,
            // About 3,500 tokens per case, and Groq's free limit is 8,000 per minute.
            ai.Provider == AiProvider.Groq
                ? TimeSpan.FromSeconds(40)
                : TimeSpan.Zero
        );

        var results = await runner.RunAsync(
            cases,
            r =>
                Console.Error.WriteLine(
                    $"{r.LetterId}: {r.Error ?? (r.Agrees ? "agrees" : "differs")}"
                ),
            CancellationToken.None
        );
        var report = EvalReport.Create(
            $"{ai.Provider}: {ai.Model}",
            DateTimeOffset.UtcNow,
            results
        );
        Console.WriteLine(report.ToMarkdown());

        if (results.Count < cases.Count)
        {
            Console.Error.WriteLine(
                "Stopped early after repeated failures. Run again later to continue."
            );
        }

        // A partial run must not replace the published results.
        if (results.Count == set.Cases.Count)
        {
            Directory.CreateDirectory("evals/results");
            await File.WriteAllTextAsync("evals/results/latest.md", report.ToMarkdown());
            await File.WriteAllTextAsync(
                "evals/results/latest.json",
                JsonSerializer.Serialize(report, Json) + "\n"
            );
        }

        return report.Passed && results.Count == cases.Count ? 0 : 1;
    }
}
