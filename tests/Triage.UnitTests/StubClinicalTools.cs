using Microsoft.Extensions.AI;
using Triage.Core.Workflow;

namespace Triage.UnitTests;

/// <param name="answer">Answers a lookup by tool name. By default every lookup fails.</param>
internal sealed class StubClinicalTools(
    Func<string, CancellationToken, Task<string>>? answer = null
) : IClinicalToolsProvider, IClinicalTools
{
    private static readonly string[] Names =
    [
        "search_guidelines",
        "get_medications",
        "delete_patient",
        "get_recent_results",
        "get_patient_summary",
    ];

    public List<string> OpenedFor { get; } = [];

    public List<string> Called { get; } = [];

    public IReadOnlyList<AIFunctionDeclaration> Tools { get; } =
    [.. Names.Select(name => AIFunctionFactory.Create((string? query) => query, name))];

    public Task<IClinicalTools> OpenAsync(string patientId, CancellationToken cancellationToken)
    {
        OpenedFor.Add(patientId);
        return Task.FromResult<IClinicalTools>(this);
    }

    public Task<string> CallAsync(
        string tool,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken
    )
    {
        Called.Add(tool);
        return answer is null
            ? Task.FromException<string>(new InvalidOperationException("No answer"))
            : answer(tool, cancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
