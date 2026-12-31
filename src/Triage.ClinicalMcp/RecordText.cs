using System.Globalization;
using Triage.Core.Domain;

namespace Triage.ClinicalMcp;

/// <summary>
/// Writes a record as short lines of plain text, so the model can quote it word for word and the quote can be
/// checked. Leaves out the name, patient ID and full date of birth, which triage does not need.
/// </summary>
public static class RecordText
{
    public static string Record(Patient patient) =>
        $"{Summary(patient)}\n\nMedicines:\n{Medications(patient)}\n\nTest results:\n{Results(patient)}";

    public static string Summary(Patient patient) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"""
            Sex: {patient.Sex}
            Year of birth: {patient.DateOfBirth.Year}
            Conditions: {List(patient.Conditions)}
            Allergies: {List(patient.Allergies)}
            """
        );

    public static string Medications(Patient patient) =>
        patient.Medications.Count == 0
            ? "No medicines are recorded."
            : Lines(
                patient.Medications.Select(m => $"{m.Name}, {m.Dose}, started {Date(m.Started)}")
            );

    public static string Results(Patient patient) =>
        patient.Results.Count == 0
            ? "No results are recorded."
            : Lines(
                patient
                    .Results.OrderByDescending(r => r.TakenOn)
                    .Select(r =>
                        $"{Date(r.TakenOn)}: {r.Test} {r.Value} {r.Unit}{(r.Abnormal ? " (abnormal)" : "")}"
                    )
            );

    // "None recorded" rather than "none": an empty record does not prove there is nothing.
    private static string List(IReadOnlyList<string> items) =>
        items.Count == 0 ? "none recorded" : string.Join(", ", items);

    private static string Lines(IEnumerable<string> lines) => string.Join('\n', lines);

    private static string Date(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
