using System.Text.Json;
using Triage.Core.Domain;

namespace Triage.Core.Data;

/// <summary>The fictional patients, letters and guidelines the demo runs on. Fails fast if they are inconsistent.</summary>
public sealed class SyntheticData
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private SyntheticData(
        IReadOnlyDictionary<string, Patient> patients,
        IReadOnlyDictionary<string, ReferralLetter> letters,
        IReadOnlyDictionary<string, Guideline> guidelines
    )
    {
        Patients = patients;
        Letters = letters;
        Guidelines = guidelines;
    }

    public IReadOnlyDictionary<string, Patient> Patients { get; }

    public IReadOnlyDictionary<string, ReferralLetter> Letters { get; }

    public IReadOnlyDictionary<string, Guideline> Guidelines { get; }

    public static SyntheticData Load(string directory)
    {
        var patients = Read<Patient>(Path.Combine(directory, "patients.json"))
            .ToDictionary(p => p.Id);

        var lettersDirectory = Path.Combine(directory, "letters");
        var letters = Read<LetterEntry>(Path.Combine(lettersDirectory, "index.json"))
            .Select(e => new ReferralLetter(
                e.Id,
                e.PatientId,
                e.Subject,
                e.From,
                e.ReceivedAt,
                File.ReadAllText(Path.Combine(lettersDirectory, $"{e.Id}.txt"))
            ))
            .ToDictionary(l => l.Id);

        foreach (var letter in letters.Values.Where(l => !patients.ContainsKey(l.PatientId)))
        {
            throw new InvalidDataException(
                $"Letter {letter.Id} refers to unknown patient {letter.PatientId}."
            );
        }

        var guidelines = Directory
            .EnumerateFiles(Path.Combine(directory, "guidelines"), "*.md")
            .Select(ReadGuideline)
            .ToDictionary(g => g.Id);

        return new SyntheticData(patients, letters, guidelines);
    }

    private static List<T> Read<T>(string path) =>
        JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"{path} is empty.");

    private static Guideline ReadGuideline(string path)
    {
        var text = File.ReadAllText(path);
        var title = text.Split('\n', 2)[0];
        return title.StartsWith("# ", StringComparison.Ordinal)
            ? new Guideline(Path.GetFileNameWithoutExtension(path), title[2..].Trim(), text)
            : throw new InvalidDataException($"{path} must start with a '# ' title.");
    }

    private sealed record LetterEntry(
        string Id,
        string PatientId,
        string Subject,
        string From,
        DateTimeOffset ReceivedAt
    );
}
