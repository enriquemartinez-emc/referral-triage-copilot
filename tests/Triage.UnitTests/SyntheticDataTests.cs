using Triage.Core.Data;
using Triage.Core.Domain;

namespace Triage.UnitTests;

public class SyntheticDataTests
{
    private static readonly SyntheticData Data = SyntheticData.Load(
        Path.Combine(AppContext.BaseDirectory, "data")
    );

    [Fact]
    public void Loads_the_whole_data_set()
    {
        Assert.Equal(10, Data.Patients.Count);
        Assert.Equal(12, Data.Letters.Count);
        Assert.Equal(6, Data.Guidelines.Count);
    }

    [Fact]
    public void Ages_in_letters_match_the_patient_record() =>
        Assert.All(Data.Letters.Values, letter => AssertAgeMatches(letter, Data));

    internal static void AssertAgeMatches(ReferralLetter letter, SyntheticData data)
    {
        var received = DateOnly.FromDateTime(letter.ReceivedAt.UtcDateTime);
        var born = data.Patients[letter.PatientId].DateOfBirth;
        var age =
            received.Year
            - born.Year
            - (received < born.AddYears(received.Year - born.Year) ? 1 : 0);

        Assert.Contains($"{age}-year-old", letter.Text, StringComparison.Ordinal);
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
}
