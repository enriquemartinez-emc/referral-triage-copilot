# Backlog

Each milestone ends in something that runs. Only the current and next milestones are detailed.
These become GitHub issues once the repository is published.

## M1 Skeleton (done)
- Solution, shared build settings, Aspire AppHost, ServiceDefaults
- Synthetic patients, letters and guidelines, with consistency tests
- Inbox and letter pages
- CI, Dockerfile and Compose

## M2 Thin slice

### 1. Store referrals and decisions in Postgres
Goal: referral state survives a restart.
- [ ] Postgres (pgvector image) runs from the AppHost and Compose
- [ ] EF Core migrations; letters are seeded once
- [ ] Integration tests run against Testcontainers

### 2. Define the proposal contract
Goal: a typed result that code can verify.
- [ ] Outcome, urgency, specialty, rationale, missing information, citations
- [ ] A citation holds a source ID and an exact quote
- [ ] Invalid combinations are rejected, with unit tests

### 3. Replay chat client
Goal: the app and CI run with no API key.
- [ ] `IChatClient` returning recorded responses, keyed by a hash of the request
- [ ] A missing recording fails with a clear message

### 4. First workflow: propose, wait for the clinician
Goal: the Agent Framework workflow pauses for a decision.
One model call per letter. A separate step is added in M3, when the agent looks up records and guidelines.
- [ ] Workflow ends at a `RequestPort`
- [ ] Progress is streamed over SSE as typed events
- [ ] One referral produces one trace

### 5. Read PDF letters
Goal: text with positions for highlighting.
- [ ] PdfPig extracts words and their boxes; file type, size and page limits are enforced
- [ ] A PDF without text goes to manual review

### 6. Review and decide
Goal: the clinician approves or overrides.
- [ ] Clicking a citation highlights the passage
- [ ] An override requires a reason
- [ ] One Playwright happy path runs in CI

## M3 Real agent
Groq and Ollama providers, clinical MCP server, guideline search with pgvector.

## M4 Safety
Input screening, hidden-text detection, identifier masking, verification, red-flag rules, checkpoint resume, audit log.

## M5 Evals
30 cases, runner, release thresholds in CI, quality page.

## M6 Polish
Trace timeline, README diagram and GIF, demo script.
