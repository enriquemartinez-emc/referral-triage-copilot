using Triage.Core.Domain;

namespace Triage.ClinicalMcp.Guidelines;

/// <param name="Text">The guideline title, the section heading and its points, so it makes sense on its own.</param>
public sealed record GuidelineSection(string GuidelineId, int Position, string Text)
{
    /// <summary>Splits at second-level headings. The text above the first one is only a title and a notice.</summary>
    public static IEnumerable<GuidelineSection> Split(Guideline guideline) =>
        guideline
            .Text.Split("\n## ")
            .Skip(1)
            .Select(
                (section, i) =>
                    new GuidelineSection(guideline.Id, i, $"{guideline.Title}. {section.Trim()}")
            );
}
