# Referral Triage Copilot

**An agent prepares the triage decision, a clinician makes it, and this repository proves how reliable the agent is.**

A demo of a safe agentic workflow for healthcare, built with C#/.NET 10, React and free models.

> All patients, letters and guidelines are fictional. This is not a medical device and must not be used for clinical care.

## Status
Milestone 2 of 6 is in progress. The API can propose a triage for a letter, check its quotes and wait for a clinician's
decision. **The review screen is not built yet**, and the model sees only the letter, not the patient record or the
guidelines. Only letter R-001 has a recorded response so far. See the [backlog](docs/backlog.md).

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

### Models

By default the app replays recorded model responses and needs no key. To call the real model, create a free
[Groq key](https://console.groq.com/keys) and store it outside the repository:

```sh
read -rs GROQ_KEY
dotnet user-secrets set "Groq:ApiKey" "$GROQ_KEY" --id referral-triage-copilot-api > /dev/null
unset GROQ_KEY
```

Then start the app with `Ai__Provider=Groq`. Set `Ai__RecordTo` to a folder to save the responses for replay.

## Test it

```sh
# Unit tests
dotnet test --project tests/Triage.UnitTests
npm test --prefix src/web

# Integration tests, need Docker
dotnet test --project tests/Triage.IntegrationTests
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
| `recordings` | Real model responses for replay |
| `evals` | Expected answers, kept out of the app |
| `docs/adr` | Architecture decisions |
