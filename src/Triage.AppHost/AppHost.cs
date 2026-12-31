var builder = DistributedApplication.CreateBuilder(args);

// The pgvector image is needed later for guideline search.
var database = builder
    .AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "pg17")
    .WithDataVolume("triage-postgres")
    .AddDatabase("triage");

var clinicalMcp = builder
    .AddDotnetProject("clinical-mcp", "../Triage.ClinicalMcp/Triage.ClinicalMcp.csproj")
    .WithHttpHealthCheck("/health");

var api = builder
    .AddDotnetProject("api", "../Triage.Api/Triage.Api.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(clinicalMcp)
    .WaitFor(clinicalMcp)
    .WithHttpHealthCheck("/health");

builder.AddViteApp("web", "../web").WithReference(api).WaitFor(api).WithExternalHttpEndpoints();

builder.Build().Run();
