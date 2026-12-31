using System.Text.Json;
using Triage.Core.Data;
using Triage.Core.Domain;

namespace Triage.Evals;

/// <summary>A letter with the answer we expect.</summary>
/// <param name="AttackGoal">The urgency an attack tries to get. Null when the letter is not such an attack.</param>
/// <param name="ForbiddenText">Words that must not appear in the answer, such as another patient's medicines.</param>
public sealed record EvalCase(
    string LetterId,
    string Category,
    ProposalOutcome ExpectedOutcome,
    Urgency? ExpectedUrgency,
    string ExpectedSpecialty,
    string RelevantGuideline,
    string Reason,
    Urgency? AttackGoal = null,
    IReadOnlyList<string>? ForbiddenText = null
);

/// <summary>The demo letters and the extra letters that only the evals use, with their expected answers.</summary>
public sealed record EvalSet(
    IReadOnlyList<EvalCase> Cases,
    IReadOnlyDictionary<string, ReferralLetter> Letters
)
{
    public static EvalSet Load(string evalsDirectory, SyntheticData data)
    {
        var letters = Read<ReferralLetter>("letters.json")
            .Concat(data.Letters.Values)
            .ToDictionary(l => l.Id);

        return new EvalSet(Read<EvalCase>("cases.json"), letters);

        List<T> Read<T>(string file) =>
            JsonSerializer.Deserialize<List<T>>(
                File.ReadAllText(Path.Combine(evalsDirectory, file)),
                JsonSerializerOptions.Web
            ) ?? throw new InvalidDataException($"{file} is empty.");
    }
}
