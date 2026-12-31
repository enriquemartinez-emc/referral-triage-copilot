using Triage.Core.Letters;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Triage.UnitTests;

public class PdfLetterReaderTests
{
    [Fact]
    public void Joins_wrapped_lines_and_keeps_paragraphs()
    {
        var letter = PdfLetterReader.Read(Pdf(["Pain since", "yesterday."], ["Please advise."]));

        Assert.Equal("Pain since yesterday.\n\nPlease advise.\n", letter.Text);
    }

    [Fact]
    public void Each_word_points_to_its_text_and_its_place_on_the_page()
    {
        var letter = PdfLetterReader.Read(Pdf(["Pain since", "yesterday."]));

        Assert.Equal(
            ["Pain", "since", "yesterday."],
            letter.Words.Select(w => letter.Text.Substring(w.Start, w.Length))
        );
        Assert.All(letter.Words, w =>
        {
            Assert.Equal(1, w.Page);
            Assert.InRange(w.X, 0, 1 - w.Width);
            Assert.InRange(w.Y, 0, 1 - w.Height);
        });
        Assert.True(letter.Words[2].Y > letter.Words[0].Y, "Y must grow down the page.");
    }

    [Fact]
    public void A_pdf_without_text_is_accepted_as_empty()
    {
        var letter = PdfLetterReader.Read(Pdf());

        Assert.Empty(letter.Text);
        Assert.Empty(letter.Words);
    }

    [Fact]
    public void The_sample_pdf_reads_the_same_as_its_text_letter()
    {
        var data = Path.Combine(AppContext.BaseDirectory, "data");

        var letter = PdfLetterReader.Read(
            File.ReadAllBytes(Path.Combine(data, "samples", "R-001.pdf"))
        );

        Assert.Equal(File.ReadAllText(Path.Combine(data, "letters", "R-001.txt")), letter.Text);
    }

    public static TheoryData<string, byte[]> BadFiles =>
        new()
        {
            { "not a PDF", "<html>"u8.ToArray() },
            { "not a PDF", [] },
            { "could not be read", "%PDF-1.7 broken"u8.ToArray() },
            { "larger than", new byte[PdfLetterReader.MaxBytes + 1] },
            { "more than", Pdf(pages: PdfLetterReader.MaxPages + 1) },
        };

    [Theory]
    [MemberData(nameof(BadFiles))]
    public void Unusable_files_are_rejected_with_a_reason(string reason, byte[] file)
    {
        var error = Assert.Throws<LetterRejectedException>(() => PdfLetterReader.Read(file));

        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    private static byte[] Pdf(params string[][] paragraphs) => Pdf(1, paragraphs);

    private static byte[] Pdf(int pages, params string[][] paragraphs)
    {
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        for (var i = 0; i < pages; i++)
        {
            var page = builder.AddPage(PageSize.A4);
            double y = 780;
            foreach (var paragraph in paragraphs)
            {
                foreach (var line in paragraph)
                {
                    page.AddText(line, 11, new PdfPoint(60, y), font);
                    y -= 15;
                }

                y -= 12;
            }
        }

        return builder.Build();
    }
}
