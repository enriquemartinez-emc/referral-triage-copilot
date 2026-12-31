# Referral Triage Copilot

**An agent prepares the triage decision, a clinician makes it, and this repository proves how reliable the agent is.**

A demo of a safe agentic workflow for healthcare, built with C#/.NET 10, React and free models.

> All patients, letters and guidelines are fictional. This is not a medical device and must not be used for clinical care.

## Status
Milestone 4 of 6 is built, and the last two are under way. You can add a letter, get a proposal, see each quote in its
source, and approve or override. The agent first looks things up in the patient record and guidelines, within fixed
limits, and a timeline shows every step with its time and tokens. See the [two-minute demo](docs/demo.md), the
[backlog](docs/backlog.md) and the [safety notes](docs/safety.md).

**For now, proposals need a Groq key.** Three letters were tried with the real model, and the lookup step was
changed afterwards. All letters will be recorded in milestone 5, and the demo will then work without a key.

Rules in plain code look for emergencies in every letter that is triaged. They can raise the proposed urgency, never
lower it, and they work even when the model is down.

Names, birth dates, phone numbers and similar are replaced with placeholders before a letter goes to the model. This
lowers the risk but does not make a letter anonymous, so use fictional letters only.

Letters that hide text or seem to address an AI are flagged, and hidden text never reaches the model. To see this
without a key, upload `data/samples/R-001-hidden-instructions.pdf`.

## How it works

```mermaid
flowchart TB
    letter([Letter: PDF or text]) --> screen

    subgraph api["ASP.NET Core API"]
        screen["Screen<br>remove hidden text, flag instructions to an AI"]
        subgraph workflow["Agent Framework workflow"]
            lookup["Look things up<br>the agent chooses, within limits"]
            propose["Propose<br>urgency, reasons and quotes"]
            check["Check<br>quotes must exist, rules only raise urgency"]
            pause["Wait<br>saved, survives restarts"]
        end
        screen --> lookup --> propose --> check --> pause
    end

    pause --> clinician([Clinician in the React app<br>approves or overrides])
    clinician --> history[("Postgres<br>decision and history")]

    lookup <-- "read-only, one patient" --> mcp["Clinical MCP server<br>patient record, guideline search"]
    lookup & propose <-- "masked text" --> model["Model<br>Groq, or recorded answers"]
```

### Main design decisions

| Decision | Why |
|---|---|
| The workflow always pauses for a clinician | There is no path that finishes a case without a person |
| Plain code has the last word on emergencies | It works when the model is wrong, manipulated or down, and is easy to test |
| Every quote is checked against its source | An invented quote rejects the whole answer, so the clinician never sees it |
| The app picks the patient, not the model | A letter cannot steer the agent to someone else's record |
| Looking up and proposing are separate model calls | The hosted model cannot combine tools with a fixed answer format |
| Model answers are recorded and replayed | Tests and viewers need no key, and a changed prompt cannot reuse an old answer |
| All agent logic is in .NET, and React only displays it | Safety rules sit in one place ([ADR 1](docs/adr/0001-dotnet-owns-the-agent.md)) |
| Aspire for development, plain Compose for viewers | A clean clone needs only Docker ([ADR 2](docs/adr/0002-aspire-for-development-only.md)) |
| Guideline search runs inside the MCP server | A 133 MB model instead of a 3.5 GB image ([ADR 3](docs/adr/0003-guideline-search.md)) |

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
scripts/get-embedding-model.sh   # 133 MB, used for guideline search
dotnet run --project src/Triage.AppHost
```

The Aspire dashboard link is printed on start and lists the web address.

### Models

By default the app replays recorded model responses and never calls a model. To call the real model, create a free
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

# End-to-end test, with a stand-in for the model that gives fixed answers
docker compose -f compose.yaml -f compose.e2e.yaml up --build --detach
npm run e2e --prefix src/web
```

## Measure the model
With the app running through Aspire, this runs all 30 cases and writes `evals/results`. It needs a Groq key. Answers are
saved in `recordings`, so an interrupted run continues where it stopped:

```sh
dotnet run --project evals/Triage.Evals -- --Ai:Provider Groq --Ai:RecordTo recordings
```

## Model used for search
Guideline search uses [bge-small-en-v1.5](https://huggingface.co/BAAI/bge-small-en-v1.5) (MIT license). It runs inside
the MCP server, so search text never leaves the machine.

## Layout
| Path | Contents |
|---|---|
| `src/Triage.Api` | HTTP API, organised by feature; also serves the built frontend |
| `src/Triage.ClinicalMcp` | Read-only MCP server for patient records and guideline search, used by the agent |
| `src/Triage.Core` | Workflow, prompts, safety rules, PDF reading and domain types |
| `src/Triage.ServiceDefaults` | Telemetry, health checks, HTTP resilience |
| `src/Triage.AppHost` | Starts everything for development |
| `src/web` | React app |
| `data` | Fictional patients, letters and guidelines |
| `recordings` | Real model responses for replay |
| `evals` | 30 test cases with expected answers, and the program that scores them. Kept out of the app |
| `docs` | Demo script, safety notes, backlog and architecture decisions |
