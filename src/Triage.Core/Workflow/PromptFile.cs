namespace Triage.Core.Workflow;

internal static class PromptFile
{
    public static string Read(string name)
    {
        using var stream = typeof(PromptFile).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Prompt {name} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
