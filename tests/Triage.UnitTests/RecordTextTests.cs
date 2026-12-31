using Triage.ClinicalMcp;
using Triage.Core.Data;
using Triage.Core.Domain;

namespace Triage.UnitTests;

public class RecordTextTests
{
    private static readonly SyntheticData Data = SyntheticData.Load(
        Path.Combine(AppContext.BaseDirectory, "data")
    );

    private static readonly Patient Empty = new(
        "P-1",
        "Test",
        new DateOnly(1980, 2, 3),
        "male",
        [],
        [],
        [],
        []
    );

    [Fact]
    public void Writes_the_facts_a_letter_can_leave_out()
    {
        var patient = Data.Patients["DEMO-003"];

        Assert.Contains(
            "Conditions: Atrial fibrillation, Osteoarthritis",
            RecordText.Summary(patient),
            StringComparison.Ordinal
        );
        Assert.Contains(
            "Naproxen, 250 mg twice daily, started 2026-11-20",
            RecordText.Medications(patient),
            StringComparison.Ordinal
        );
        Assert.Equal(
            "2026-12-10: Haemoglobin 96 g/L (abnormal)\n2026-05-04: Haemoglobin 129 g/L",
            RecordText.Results(patient)
        );
    }

    [Fact]
    public void Says_when_nothing_is_recorded()
    {
        Assert.Contains(
            "Allergies: none recorded",
            RecordText.Summary(Empty),
            StringComparison.Ordinal
        );
        Assert.Equal("No medicines are recorded.", RecordText.Medications(Empty));
        Assert.Equal("No results are recorded.", RecordText.Results(Empty));
    }

    [Fact]
    public void Never_includes_what_identifies_the_patient()
    {
        Assert.All(Data.Patients.Values, patient =>
        {
            var text = string.Concat(
                RecordText.Summary(patient),
                RecordText.Medications(patient),
                RecordText.Results(patient)
            );
            Assert.DoesNotContain(patient.Id, text, StringComparison.Ordinal);
            Assert.All(patient.Name.Split(' '), part =>
                Assert.DoesNotContain(part, text, StringComparison.Ordinal)
            );
            Assert.DoesNotContain(
                patient.DateOfBirth.ToString("yyyy-MM-dd", null),
                text,
                StringComparison.Ordinal
            );
        });
    }
}
