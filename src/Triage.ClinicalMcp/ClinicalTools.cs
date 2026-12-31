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
    /// <summary>One lookup for the whole record. As three, the model spent its turns before reaching a guideline.</summary>
    [McpServerTool(
        Name = "get_patient_record",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false
    )]
    [Description(
        "Returns the patient's sex, year of birth, conditions, allergies, current medicines, and test results with "
            + "abnormal ones marked."
    )]
    public string GetPatientRecord() => RecordText.Record(patient.Value);
}
