using System.ComponentModel;
using ModelContextProtocol.Server;
using Triage.ClinicalMcp.Guidelines;

namespace Triage.ClinicalMcp;

[McpServerToolType]
public sealed class GuidelineTools(GuidelineIndex index)
{
    private const int MaxQueryLength = 500;

    [McpServerTool(
        Name = "search_guidelines",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Finds the triage guidelines that best match a clinical problem. Returns up to two, best match first, "
            + "each with an ID to cite. The closest match is returned even when nothing fits well."
    )]
    public async Task<string> SearchGuidelines(
        [Description(
            "The main symptoms in a few words, for example 'sudden severe headache with vomiting'."
        )]
            string query,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > MaxQueryLength)
        {
            return $"Describe the symptoms in 1 to {MaxQueryLength} characters.";
        }

        var guidelines = await index.SearchAsync(query, cancellationToken);
        return string.Join(
            "\n\n",
            guidelines.Select(g => $"<guideline id=\"{g.Id}\">\n{g.Text.Trim()}\n</guideline>")
        );
    }
}
