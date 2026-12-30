# 1. The .NET backend owns the agent; React only displays it

Status: accepted

## Context
Agent logic could live in a TypeScript layer (Next.js, Vercel AI SDK) or in the .NET backend.

## Decision
All agent logic, tools and guardrails live in ASP.NET Core with Microsoft Agent Framework. The frontend is a static
Vite app that uses a typed REST API and server-sent events.

## Consequences
- Safety rules sit in one place, on the server, and are tested without a browser.
- One runtime to deploy, and one origin in production, so no CORS.
- We write our own streaming events instead of using ready-made chat components. That suits a review screen.
