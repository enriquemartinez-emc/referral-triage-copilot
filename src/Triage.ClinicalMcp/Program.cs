using Triage.ClinicalMcp;
using Triage.Core.Data;
using Triage.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddSingleton(SyntheticData.Load(Path.Combine(AppContext.BaseDirectory, "data")));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentPatient>();
builder.Services.AddMcpServer().WithHttpTransport().WithTools<ClinicalTools>();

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

app.Run();
