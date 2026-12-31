using System.Text.Json.Serialization;
using Triage.Api.Patients;
using Triage.Api.Persistence;
using Triage.Api.Referrals;
using Triage.Api.Triage;
using Triage.Core.Data;
using Triage.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())
);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data")));
builder.Services.AddPersistence();
builder.Services.AddTriage();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseFileServer();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapDefaultEndpoints();
app.MapPatients();
app.MapReferrals();

// Unknown API routes must stay 404 instead of returning the frontend.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

await app.Services.InitializeDatabaseAsync();
await app.RunAsync();

public partial class Program;
