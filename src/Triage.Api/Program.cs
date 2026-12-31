using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Triage.Api;
using Triage.Api.Persistence;
using Triage.Core.Ai;
using Triage.Core.Data;
using Triage.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())
);
builder.Services.AddOpenApi();
builder.Services.AddSingleton(SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data")));
builder.Services.AddDbContext<TriageDbContext>(
    (services, options) =>
        options.UseNpgsql(
            services.GetRequiredService<IConfiguration>().GetConnectionString("triage")
        )
);
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddSingleton(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    return ChatClientFactory.Create(
        configuration.GetSection("Ai").Get<AiOptions>() ?? new AiOptions(),
        configuration["Groq:ApiKey"],
        Path.Combine(AppContext.BaseDirectory, "recordings")
    );
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseFileServer();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapDefaultEndpoints();
app.MapReferrals();

// Unknown API routes must stay 404 instead of returning the frontend.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

await app.Services.InitializeDatabaseAsync();
await app.RunAsync();

public partial class Program;
