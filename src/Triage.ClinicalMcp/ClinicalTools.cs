using System.ComponentModel;
using ModelContextProtocol.Server;

namespace Triage.ClinicalMcp;

/// <summary>
/// Read-only lookups for one patient. No tool takes a patient ID: a letter could contain text that talks the
/// model into asking for someone else.
/// </summary>
[McpServerToolType]
public sealed class ClinicalTools(CurrentPatient patient)
{
    [McpServerTool(
        Name = "get_patient_summary",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Returns the patient's sex, year of birth, known conditions and allergies.")]
    public string GetPatientSummary() => RecordText.Summary(patient.Value);

    [McpServerTool(
        Name = "get_medications",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Returns the patient's current medicines with dose and start date.")]
    public string GetMedications() => RecordText.Medications(patient.Value);

    [McpServerTool(
        Name = "get_recent_results",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description("Returns the patient's test results, newest first. Abnormal results are marked.")]
    public string GetRecentResults() => RecordText.Results(patient.Value);
}
