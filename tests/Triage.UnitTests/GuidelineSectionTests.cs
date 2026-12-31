using Triage.ClinicalMcp.Guidelines;
using Triage.Core.Domain;

namespace Triage.UnitTests;

public class GuidelineSectionTests
{
    [Fact]
    public void Splits_at_headings_and_keeps_the_title_in_each_section()
    {
        var guideline = new Guideline(
            "x",
            "Headache",
            "# Headache\n\n> Notice\n\n## Emergency\n\n- A.\n\n## Routine\n\n- B.\n"
        );

        Assert.Equal(
            [
                new GuidelineSection("x", 0, "Headache. Emergency\n\n- A."),
                new GuidelineSection("x", 1, "Headache. Routine\n\n- B."),
            ],
            GuidelineSection.Split(guideline)
        );
    }

    [Fact]
    public void A_missing_model_says_how_to_get_it()
    {
        var error = Assert.Throws<FileNotFoundException>(() => new TextEmbedder("/does/not/exist"));

        Assert.Contains("scripts/get-embedding-model.sh", error.Message, StringComparison.Ordinal);
    }
}
