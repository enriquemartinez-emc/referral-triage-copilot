namespace Triage.Core.Domain;

public sealed record Patient(
    string Id,
    string Name,
    DateOnly DateOfBirth,
    string Sex,
    IReadOnlyList<string> Conditions,
    IReadOnlyList<string> Allergies,
    IReadOnlyList<Medication> Medications,
    IReadOnlyList<LabResult> Results
);

public sealed record Medication(string Name, string Dose, DateOnly Started);

public sealed record LabResult(
    string Test,
    string Value,
    string Unit,
    DateOnly TakenOn,
    bool Abnormal
);
