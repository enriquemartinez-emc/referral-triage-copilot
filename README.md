# Referral Triage Copilot

**An agent prepares the triage decision, a clinician makes it, and this repository proves how reliable the agent is.**

A demo of a safe agentic workflow for healthcare, built with C#/.NET 10, React and free models.

> All patients, letters and guidelines are fictional. This is not a medical device and must not be used for clinical care.

## Status
Milestone 1 of 6: the inbox and letters work. **The agent is not built yet.** See the [backlog](docs/backlog.md).

## Run it

With only Docker:

```sh
docker compose up --build
```

- App: http://localhost:8080
- Traces and metrics: http://localhost:18888

For development, with the .NET 10 SDK and Node 24 or newer:

```sh
npm ci --prefix src/web
dotnet run --project src/Triage.AppHost
```

The Aspire dashboard link is printed on start and lists the web address.

## Test it

```sh
dotnet test --solution Triage.slnx
npm test --prefix src/web
```

## Layout
| Path | Contents |
|---|---|
| `src/Triage.Api` | HTTP API; also serves the built frontend |
| `src/Triage.Core` | Domain types and synthetic data loading |
| `src/Triage.ServiceDefaults` | Telemetry, health checks, HTTP resilience |
| `src/Triage.AppHost` | Starts everything for development |
| `src/web` | React app |
| `data` | Fictional patients, letters and guidelines |
| `evals` | Expected answers, kept out of the app |
| `docs/adr` | Architecture decisions |
