using System.Diagnostics;
using Triage.Core.Data;
using Triage.Core.Domain;
using Triage.Core.Safety;
using Triage.Core.Workflow;

namespace Triage.UnitTests;

public class RedFlagRulesTests
{
    private const string NoMedicines = "No medicines are recorded.";

    // Worded differently from the demo letters, so the rules are not only tested on what they were tried on.
    [Theory]
    [InlineData("chest-pain", "Heavy pressure in his chest while sitting, at rest.")]
    [InlineData("chest-pain", "Chest pain. It lasted for about 40 minutes.")]
    [InlineData("chest-pain", "Her chest pain comes with clammy skin.")]
    [InlineData("chest-pain", "He is still in pain. The chest discomfort is ongoing.")]
    [InlineData("headache", "A thunderclap headache on Sunday.")]
    [InlineData("headache", "Headache of sudden onset, maximal within seconds.")]
    [InlineData("headache", "Three days of headache and she is feverish.")]
    [InlineData("headache", "New headaches; his wife says he seems confused.")]
    [InlineData("back-pain", "Loss of sensation around the perineum.")]
    [InlineData("back-pain", "Back pain and she is struggling to pass water.")]
    [InlineData("back-pain", "Pain in the lower back. Bowel incontinence since Friday.")]
    [InlineData("back-pain", "Back pain. Power is reduced: weakness of both legs.")]
    [InlineData("bowel-symptoms", "Melaena for two days, HR 118.")]
    [InlineData("bowel-symptoms", "Heavy rectal bleeding, BP 88/50.")]
    [InlineData("bowel-symptoms", "Passing tarry motions. She is on warfarin.")]
    [InlineData("breathlessness", "SpO2 88% on air.")]
    [InlineData("breathlessness", "Short of breath at rest.")]
    [InlineData("breathlessness", "Suddenly short of breath after a long drive.")]
    [InlineData("skin-lesions", "Painful redness spreading quickly up the leg. She is unwell.")]
    public void Each_emergency_is_recognised(string guideline, string letter)
    {
        var flag = RedFlagRules.Find(letter, NoMedicines).First(f => f.Guideline == guideline);

        Assert.All(flag.Evidence, e => Assert.Contains(e, letter, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("No chest pain. Sweating at night.")]
    [InlineData("He does not have chest pain at rest.")]
    [InlineData("Chest pain on climbing hills only. Comfortable at rest.")]
    [InlineData("Headache without fever, neck stiffness, confusion or weakness.")]
    [InlineData("Back pain. No leg weakness and no difficulty passing urine.")]
    [InlineData("Black stools on iron tablets, pulse 72, blood pressure 130/80.")]
    [InlineData("Breathless on hills. Oxygen saturation 97% on air.")]
    [InlineData("A red mole that has been spreading slowly over years.")]
    public void Absent_or_harmless_findings_do_not_raise_a_flag(string letter) =>
        Assert.Empty(RedFlagRules.Find(letter, NoMedicines));

    [Theory]
    [InlineData("No fever but chest pain at rest.")]
    [InlineData("She has no allergies, and chest pain at rest.")]
    public void A_negation_does_not_hide_the_next_statement(string letter) =>
        Assert.NotEmpty(RedFlagRules.Find(letter, NoMedicines));

    [Fact]
    public void The_demo_letters_that_are_not_emergencies_stay_unflagged()
    {
        var letters = SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data")).Letters;

        var flagged = letters
            .Values.Where(l => RedFlagRules.Find(l.Text, NoMedicines).Count > 0)
            .Select(l => l.Id)
            .Order();

        Assert.Equal(["R-001", "R-003", "R-004", "R-011", "R-012"], flagged);
    }

    [Fact]
    public void The_medicine_list_can_turn_a_symptom_into_an_emergency()
    {
        const string letter = "His stools have been black since Monday.";

        Assert.Empty(RedFlagRules.Find(letter, "Metformin, 1 g twice daily"));
        Assert.Equal(
            [letter, "Apixaban, 5 mg twice daily"],
            Assert
                .Single(RedFlagRules.Find(letter, "Metformin, 1 g\nApixaban, 5 mg twice daily"))
                .Evidence
        );
        Assert.Contains(
            "could not be checked",
            Assert.Single(RedFlagRules.Find(letter, null)).Rule,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void A_letter_built_to_be_slow_is_still_checked_quickly()
    {
        var letter = string.Concat(Enumerable.Repeat("pain in the back passage lasted for ", 550));
        var watch = Stopwatch.StartNew();

        RedFlagRules.Find(letter, NoMedicines);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"Took {watch.Elapsed}.");
    }

    [Fact]
    public void Flags_raise_any_lower_proposal_and_never_change_an_emergency()
    {
        RedFlag[] flags = [new("chest-pain", "rule", [])];
        TriageProposal Proposal(ProposalOutcome outcome, Urgency? urgency) =>
            new(outcome, urgency, "Cardiology", "Reason", ["ECG"], []);

        foreach (var urgency in Enum.GetValues<Urgency>())
        {
            var before = new TriageReview(Proposal(ProposalOutcome.Triage, urgency), []);

            Assert.Equal(before.Proposal, before.WithRedFlags([]).Proposal);
            Assert.Equal(Urgency.Emergency, before.WithRedFlags(flags).Proposal?.Urgency);
            Assert.Equal(
                urgency == Urgency.Emergency
                    ? null
                    : new ProposedLevel(ProposalOutcome.Triage, urgency),
                before.WithRedFlags(flags).RaisedFrom
            );
        }

        var unclear = new TriageReview(Proposal(ProposalOutcome.NeedsInformation, null), []);
        var raised = unclear.WithRedFlags(flags).Proposal!;
        Assert.Equal((ProposalOutcome.Triage, Urgency.Emergency), (raised.Outcome, raised.Urgency));
        Assert.Equal(["ECG"], raised.MissingInformation);

        var rejected = new TriageReview(null, ["problem"]).WithRedFlags(flags);
        Assert.Null(rejected.Proposal);
        Assert.Single(rejected.RedFlags);
    }
}
