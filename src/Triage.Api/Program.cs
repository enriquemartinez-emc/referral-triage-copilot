using Triage.Api;
using Triage.Core.Data;
using Triage.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddSingleton(SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data")));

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

app.Run();

public partial class Program;
