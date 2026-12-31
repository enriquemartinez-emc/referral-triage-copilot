using Triage.Core.Data;
using Triage.Core.Safety;

namespace Triage.UnitTests;

/// <summary>All names and numbers are made up. Phone numbers are from ranges reserved for fiction.</summary>
public class IdentifierMaskTests
{
    private static readonly IdentifierMask Mask = new(
        new PatientIdentity("DEMO-042", "Willa Brown", new DateOnly(1950, 2, 1)),
        "Dr Priya Holt, Fernhill Practice"
    );

    [Theory]
    [InlineData("Willa Brown is unwell.", "[NAME] is unwell.")]
    [InlineData("WILLA\nBROWN is unwell.", "[NAME] is unwell.")]
    [InlineData("Willa's rash. Mrs Brown agrees.", "[NAME]'s rash. Mrs [NAME] agrees.")]
    [InlineData("A brown rash.", "A brown rash.")]
    [InlineData("Born 1 February 1950.", "Born [DATE OF BIRTH].")]
    [InlineData("DOB 01/02/1950, seen 03/12/2026.", "DOB [DATE OF BIRTH], seen 03/12/2026.")]
    [InlineData("Record DEMO-042.", "Record [NUMBER].")]
    [InlineData("Her son, Mr Tom O'Neil, called.", "Her son, Mr [NAME], called.")]
    [InlineData(
        "Seen by Dr Marsh\n\nBlood pressure 120/80",
        "Seen by Dr [NAME]\n\nBlood pressure 120/80"
    )]
    [InlineData("Yours, Priya Holt, Fernhill Practice", "Yours, [NAME], [ADDRESS]")]
    [InlineData("Ring 01632 960 123 or +44 7700 900123.", "Ring [NUMBER] or [NUMBER].")]
    [InlineData("Ring (555) 010-0199 today", "Ring [NUMBER] today")]
    [InlineData("Write to w.brown@example.com.", "Write to [EMAIL].")]
    [InlineData("NHS number: 999 000 0000", "NHS number: [NUMBER]")]
    [InlineData("Hospital no. AB12345", "Hospital no. [NUMBER]")]
    [InlineData("Lives at 12 Mill Lane, ZZ9 9ZZ.", "Lives at [ADDRESS], [ADDRESS].")]
    public void Identifying_details_are_replaced(string text, string expected) =>
        Assert.Equal(expected, Mask.Apply(text).Text);

    [Fact]
    public void The_clinical_content_of_the_demo_letters_and_guidelines_is_untouched()
    {
        var data = SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data"));

        Assert.All(data.Letters.Values, l =>
        {
            var p = data.Patients[l.PatientId];
            var mask = new IdentifierMask(new(p.Id, p.Name, p.DateOfBirth), l.From);
            Assert.Equal(l.Text, mask.Apply(l.Text).Text);
        });
        Assert.All(data.Guidelines.Values, g => Assert.Equal(g.Text, Mask.Apply(g.Text).Text));
    }

    [Theory]
    [InlineData("[NAME] has chest pain", "Willa Brown has chest pain")]
    [InlineData("has chest pain.", "has chest pain.")]
    [InlineData("Ring [NUMBER] today", "Ring 01632 960 123 today")]
    [InlineData("her husband, Mr [NAME]", "her husband, Mr Bo Brown")]
    [InlineData("NAME] has chest", "Willa Brown has chest")]
    public void A_quote_is_restored_to_the_original_words(string quote, string expected)
    {
        var masked = Mask.Apply(
            "Willa Brown has chest pain. Ring 01632 960 123 today and ask for her husband, Mr Bo Brown."
        );

        Assert.Equal(expected, masked.Restore(quote));
    }

    [Fact]
    public void A_quote_that_is_not_there_cannot_be_restored() =>
        Assert.Null(Mask.Apply("Willa is well.").Restore("Willa is"));

    [Fact]
    public void A_name_we_do_not_know_slips_through() =>
        // Documents a known limit: only names from the record, the sender and after a title are found.
        Assert.Equal("Her sister Nadia called.", Mask.Apply("Her sister Nadia called.").Text);
}
