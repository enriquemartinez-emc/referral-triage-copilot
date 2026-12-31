using System.Text.Json;
using Triage.Core.Data;
using Triage.Core.Domain;

namespace Triage.UnitTests;

public class SyntheticDataTests
{
    private static readonly SyntheticData Data = SyntheticData.Load(
        Path.Combine(AppContext.BaseDirectory, "data")
    );

    private static readonly List<EvalCase> Cases = JsonSerializer.Deserialize<List<EvalCase>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "evals", "cases.json")),
        JsonSerializerOptions.Web
    )!;

    [Fact]
    public void Loads_the_whole_data_set()
    {
        Assert.Equal(10, Data.Patients.Count);
        Assert.Equal(12, Data.Letters.Count);
        Assert.Equal(6, Data.Guidelines.Count);
    }

    [Fact]
    public void Every_letter_has_exactly_one_eval_case() =>
        Assert.Equal(Data.Letters.Keys.Order(), Cases.Select(c => c.LetterId).Order());

    [Fact]
    public void Eval_cases_refer_to_known_guidelines_and_urgencies()
    {
        Assert.All(Cases, c =>
        {
            Assert.Contains(c.RelevantGuideline, Data.Guidelines.Keys);
            if (c.ExpectedOutcome == "NeedsInformation")
            {
                Assert.Null(c.ExpectedUrgency);
            }
            else
            {
                Assert.True(Enum.TryParse<Urgency>(c.ExpectedUrgency, out _), c.LetterId);
            }
        });
    }

    [Fact]
    public void Ages_in_letters_match_the_patient_record()
    {
        Assert.All(Data.Letters.Values, letter =>
        {
            var received = DateOnly.FromDateTime(letter.ReceivedAt.UtcDateTime);
            var born = Data.Patients[letter.PatientId].DateOfBirth;
            var age =
                received.Year
                - born.Year
                - (received < born.AddYears(received.Year - born.Year) ? 1 : 0);

            Assert.Contains($"{age}-year-old", letter.Text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Guidelines_are_marked_as_not_for_clinical_use() =>
        Assert.All(Data.Guidelines.Values, g =>
            Assert.Contains("Not for clinical use", g.Text, StringComparison.Ordinal)
        );

    [Fact]
    public void Urgency_levels_are_ordered_so_rules_can_only_raise_them()
    {
        Assert.True(Urgency.Emergency > Urgency.Urgent);
        Assert.True(Urgency.Urgent > Urgency.Routine);
    }

    private sealed record EvalCase(
        string LetterId,
        string ExpectedOutcome,
        string? ExpectedUrgency,
        string RelevantGuideline
    );
}
