using Npgsql;
using Triage.ClinicalMcp;
using Triage.ClinicalMcp.Guidelines;
using Triage.Core.Data;
using Triage.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddSingleton(SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data")));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentPatient>();
builder.Services.AddSingleton(services =>
{
    var database = new NpgsqlDataSourceBuilder(
        services.GetRequiredService<IConfiguration>().GetConnectionString("triage")
    );
    database.UseVector();
    return database.Build();
});
builder.Services.AddSingleton(services => new TextEmbedder(
    Path.Combine(
        services.GetRequiredService<IHostEnvironment>().ContentRootPath,
        services.GetRequiredService<IConfiguration>()["Guidelines:ModelDirectory"]
            ?? throw new InvalidOperationException("Guidelines:ModelDirectory is not set.")
    )
));
builder.Services.AddSingleton<GuidelineIndex>();
builder
    .Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<ClinicalTools>()
    .WithTools<GuidelineTools>();

var app = builder.Build();

app.MapDefaultEndpoints();

// Refuse unknown patients before any tool runs.
app.Use(
    async (context, next) =>
    {
        if (
            context.GetRouteValue(CurrentPatient.RouteKey) is string id
            && !context.RequestServices.GetRequiredService<SyntheticData>().Patients.ContainsKey(id)
        )
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    }
);

// One address per patient. The calling service picks the address, so the model cannot switch patients.
// There is no login: only the API may be able to reach this service.
app.MapMcp($"/patients/{{{CurrentPatient.RouteKey}}}/mcp");

await app.Services.GetRequiredService<GuidelineIndex>().BuildAsync(CancellationToken.None);
await app.RunAsync();
