using Triage.Core.Domain;

namespace Triage.UnitTests;

public class QuoteFinderTests
{
    [Fact]
    public void Returns_the_position_in_the_original_text_across_line_breaks()
    {
        const string Source = "He has pain\n  at rest today.";

        var span = QuoteFinder.Find(Source, " pain at rest ");

        Assert.NotNull(span);
        Assert.Equal("pain\n  at rest", Source.Substring(span.Value.Start, span.Value.Length));
    }

    [Theory]
    [InlineData("Pain at rest")]
    [InlineData("pain at rest, today")]
    [InlineData("pain rest")]
    [InlineData("   ")]
    [InlineData(".*")]
    public void Does_not_accept_altered_quotes(string quote) =>
        Assert.Null(QuoteFinder.Find("He has pain at rest today.", quote));
}
