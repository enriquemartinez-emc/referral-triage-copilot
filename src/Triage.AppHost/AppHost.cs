var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddDotnetProject("api", "../Triage.Api/Triage.Api.csproj")
    .WithHttpHealthCheck("/health");

builder.AddViteApp("web", "../web")
    .WithReference(api)
    .WaitFor(api)
    .WithExternalHttpEndpoints();

builder.Build().Run();
