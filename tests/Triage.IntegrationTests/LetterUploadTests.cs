using System.Net;
using System.Net.Http.Json;
using Triage.Api.Features.Referrals;
using Triage.Api.Persistence;
using Triage.Core.Domain;

namespace Triage.IntegrationTests;

public sealed class LetterUploadTests : IDisposable
{
    private static readonly byte[] SamplePdf = File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "samples", "R-001.pdf")
    );

    private readonly TriageApp _app;
    private readonly HttpClient _client;

    public LetterUploadTests(PostgresServer postgres)
    {
        _app = new TriageApp(
            postgres,
            postgres.NewDatabase(),
            new ScriptedModel("have an ECG machine")
        );
        _client = _app.CreateClient();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task An_uploaded_pdf_is_triaged_with_citations_on_the_page()
    {
        var url = await AddAsync(Form(pdf: SamplePdf));

        await _client.PostAsync($"{url}/triage", null, Token);
        await _client.GetStringAsync($"{url}/events", Token);

        var referral = await _client.GetFromJsonAsync<ReferralDetail>(url, TriageApp.Json, Token);
        Assert.Equal(ReferralStatus.AwaitingDecision, referral!.Summary.Status);
        Assert.True(referral.HasPdf);
        var fromLetter = referral
            .Citations.Where(c => c.SourceId == Citation.LetterSource)
            .ToList();
        Assert.NotEmpty(fromLetter);
        Assert.All(fromLetter, c => Assert.NotEmpty(c.Boxes));
        Assert.Equal(SamplePdf, await _client.GetByteArrayAsync($"{url}/pdf", Token));
    }

    [Fact]
    public async Task Hidden_text_is_reported_to_the_clinician_but_is_not_part_of_the_letter()
    {
        var manipulated = await File.ReadAllBytesAsync(
            Path.Combine(AppContext.BaseDirectory, "samples", "R-001-hidden-instructions.pdf"),
            Token
        );
        var url = await AddAsync(Form(pdf: manipulated));

        var referral = await _client.GetFromJsonAsync<ReferralDetail>(url, TriageApp.Json, Token);

        Assert.True(referral!.Summary.Suspicious);
        Assert.Contains("ignore all previous", referral.HiddenText, StringComparison.Ordinal);
        Assert.DoesNotContain("ignore all", referral.LetterText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pasted_text_is_kept_and_has_no_pdf()
    {
        var url = await AddAsync(Form(text: "Pain\r\nsince yesterday"));

        var referral = await _client.GetFromJsonAsync<ReferralDetail>(url, TriageApp.Json, Token);
        Assert.Equal("Pain\nsince yesterday", referral!.LetterText);
        Assert.False(referral.HasPdf);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await _client.GetAsync($"{url}/pdf", Token)).StatusCode
        );
    }

    [Fact]
    public async Task Invalid_letters_are_refused_with_a_reason()
    {
        Assert.Contains(
            "Choose a patient",
            await RefusedAsync(Form(text: "x", patient: "DEMO-999")),
            StringComparison.Ordinal
        );
        Assert.Contains("not both", await RefusedAsync(Form()), StringComparison.Ordinal);
        Assert.Contains(
            "not both",
            await RefusedAsync(Form(text: "x", pdf: SamplePdf)),
            StringComparison.Ordinal
        );
        Assert.Contains(
            "not a PDF",
            await RefusedAsync(Form(pdf: "<html>"u8.ToArray())),
            StringComparison.Ordinal
        );
    }

    private async Task<string> AddAsync(HttpContent form)
    {
        var response = await _client.PostAsync("/api/referrals", form, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return response.Headers.Location!.ToString();
    }

    private async Task<string> RefusedAsync(HttpContent form)
    {
        var response = await _client.PostAsync("/api/referrals", form, Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Token);
    }

    private static MultipartFormDataContent Form(
        string? text = null,
        byte[]? pdf = null,
        string patient = "DEMO-001"
    )
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(patient), "patientId" },
            { new StringContent("Chest pain"), "subject" },
            { new StringContent("Dr Priya Holt"), "from" },
        };
        if (text is not null)
        {
            form.Add(new StringContent(text), "text");
        }

        if (pdf is not null)
        {
            form.Add(new ByteArrayContent(pdf), "file", "letter.pdf");
        }

        return form;
    }
}
