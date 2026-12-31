using Triage.Core.Data;
using Triage.Core.Domain;

namespace Triage.ClinicalMcp;

/// <summary>The patient named in the request's address.</summary>
public sealed class CurrentPatient(IHttpContextAccessor http, SyntheticData data)
{
    public const string RouteKey = "patientId";

    public Patient Value =>
        http.HttpContext?.GetRouteValue(RouteKey) is string id
        && data.Patients.TryGetValue(id, out var patient)
            ? patient
            : throw new InvalidOperationException("The request does not name a known patient.");
}
