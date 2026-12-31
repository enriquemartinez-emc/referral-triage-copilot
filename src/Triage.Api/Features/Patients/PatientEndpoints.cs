using Microsoft.AspNetCore.Http.HttpResults;
using Triage.Core.Data;

namespace Triage.Api.Features.Patients;

public sealed record PatientOption(string Id, string Name);

public static class PatientEndpoints
{
    public static void MapPatients(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/patients", List).WithTags("Patients").WithName("ListPatients");

    private static Ok<List<PatientOption>> List(SyntheticData data) =>
        TypedResults.Ok(
            data.Patients.Values.Select(p => new PatientOption(p.Id, p.Name))
                .OrderBy(p => p.Name)
                .ToList()
        );
}
