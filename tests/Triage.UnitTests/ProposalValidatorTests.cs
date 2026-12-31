using System.Text.Json;
using Triage.Core.Domain;

namespace Triage.UnitTests;

public class ProposalValidatorTests
{
    private static readonly Dictionary<string, string> Sources = new()
    {
        ["letter"] = "She has chest pain at rest,\nwith sweating. Pulse 94.",
        ["guideline"] = "Chest pain that is still present today.",
    };

    private static readonly TriageProposal Valid = new(
        ProposalOutcome.Triage,
        Urgency.Emergency,
        "Cardiology",
        "Pain at rest with sweating.",
        [],
        [new Citation("letter", "chest pain at rest")]
    );

    private static readonly TriageProposal ValidNeedsInformation = Valid with
    {
        Outcome = ProposalOutcome.NeedsInformation,
        Urgency = null,
        MissingInformation = ["When the pain started"],
    };

    [Fact]
    public void Valid_proposals_have_no_problems()
    {
        Assert.Empty(ProposalValidator.Validate(Valid, Sources));
        Assert.Empty(ProposalValidator.Validate(ValidNeedsInformation, Sources));
    }

    public static TheoryData<string, TriageProposal> InvalidProposals =>
        new()
        {
            { "needs an urgency", Valid with { Urgency = null } },
            { "not a known level", Valid with { Urgency = (Urgency)99 } },
            { "not a known value", Valid with { Outcome = (ProposalOutcome)99 } },
            {
                "must not have an urgency",
                ValidNeedsInformation with
                {
                    Urgency = Urgency.Routine,
                }
            },
            { "what is missing", ValidNeedsInformation with { MissingInformation = [" "] } },
            { "specialty is empty", Valid with { Specialty = " " } },
            { "rationale is empty", Valid with { Rationale = "" } },
            { "At least one citation", Valid with { Citations = [] } },
            { "unknown source", Valid with { Citations = [new("other", "chest pain at rest")] } },
            { "too short", Valid with { Citations = [new("letter", "pain")] } },
            { "not in its source", Valid with { Citations = [new("letter", "no chest pain")] } },
            {
                "not in its source",
                Valid with
                {
                    Citations = [new("guideline", "chest pain at rest")],
                }
            },
        };

    [Theory]
    [MemberData(nameof(InvalidProposals))]
    public void Each_kind_of_invalid_proposal_is_rejected(string expected, TriageProposal proposal)
    {
        var problem = Assert.Single(ProposalValidator.Validate(proposal, Sources));

        Assert.Contains(expected, problem, StringComparison.Ordinal);
    }

    [Fact]
    public void One_bad_citation_is_enough_to_reject_a_proposal()
    {
        var proposal = Valid with
        {
            Citations = [.. Valid.Citations, new Citation("letter", "no history of cancer")],
        };

        Assert.StartsWith(
            "Citation 2",
            Assert.Single(ProposalValidator.Validate(proposal, Sources)),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void Problems_never_repeat_model_output()
    {
        var proposal = Valid with { Citations = [new("SECRET-ID", "SECRET quote text")] };

        Assert.DoesNotContain(
            "SECRET",
            string.Concat(ProposalValidator.Validate(proposal, Sources)),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void Enums_are_written_as_names()
    {
        var json = JsonSerializer.Serialize(Valid, JsonSerializerOptions.Web);

        Assert.Contains(
            "\"outcome\":\"Triage\",\"urgency\":\"Emergency\"",
            json,
            StringComparison.Ordinal
        );
    }
}
