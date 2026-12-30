# 2. Aspire for development, plain Compose for viewers

Status: accepted

## Context
Aspire can generate Docker Compose files. We tried it with Aspire 17.0.2: the generated file refers to a prebuilt image
and has no build step, so a fresh clone could not run it without publishing images first.

## Decision
Use the AppHost for development only. Keep a small handwritten `Dockerfile` and `compose.yaml` that build from source.

## Consequences
- A clean clone runs with only Docker installed.
- New services must be added in two places. CI starts the Compose stack to catch differences.
