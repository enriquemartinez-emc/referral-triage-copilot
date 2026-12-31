using Microsoft.Extensions.AI;

namespace Triage.Core.Workflow;

public interface IClinicalToolsProvider
{
    /// <summary>Opens the lookups for one patient. The patient comes from the referral, never from the model.</summary>
    Task<IClinicalTools> OpenAsync(string patientId, CancellationToken cancellationToken);
}

/// <summary>Read-only lookups for a single patient.</summary>
public interface IClinicalTools : IAsyncDisposable
{
    IReadOnlyList<AIFunctionDeclaration> Tools { get; }

    /// <summary>Runs a lookup and returns its text. Throws when the lookup fails.</summary>
    Task<string> CallAsync(
        string tool,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken
    );
}
