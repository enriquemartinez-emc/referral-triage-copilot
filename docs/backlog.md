# Backlog

**Now:** milestone 3, a real agent. **Next task:** [#20 Investigation step](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/20).

| Milestone | What you can do when it is finished | Tasks done | Status |
|---|---|---|---|
| [M1 Skeleton](#m1-skeleton) | Browse fictional letters in a running app | 4 of 4 | Done |
| [M2 Thin slice](#m2-thin-slice) | Upload a letter, get a proposal, check its quotes, decide | 6 of 6 | Done |
| [M3 Real agent](#m3-real-agent) | Watch the agent use the patient record and guidelines | 2 of 4 | **In progress** |
| [M4 Safety](#m4-safety) | See a manipulated letter get caught | 0 of 5 | Planned |
| [M5 Evals](#m5-evals) | See how reliable the agent is, with numbers | 0 of 5 | Planned |
| [M6 Polish](#m6-polish) | Show it to someone in two minutes | 0 of 4 | Planned |

A box is ticked only when the item is built and tested. Steps for M4 to M6 may change as we learn from M3.

## How the flow grows

| Step | Today | When finished |
|---|---|---|
| Read the letter | Text or PDF | Also flags hidden text and embedded instructions (M4) |
| Look things up | Not yet; the lookup server exists | Patient record and guidelines (M3) |
| Propose | One model call, from the letter only | Also uses what was looked up (M3) |
| Check | Format is valid, every quote exists in the letter | Also checks red flags, which can only raise urgency (M4) |
| Decide | Clinician approves or overrides | Also keeps a full audit log (M4) |

## M1 Skeleton
- [x] Solution, Aspire AppHost and ServiceDefaults
- [x] Fictional patients, letters and guidelines, with consistency tests
- [x] Inbox and letter pages
- [x] CI, Dockerfile and Compose

## M2 Thin slice

**[#1](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/1) Store referrals in Postgres**
- [x] Postgres runs from the AppHost and Compose
- [x] Migrations, and letters seeded once
- [x] Integration tests with Testcontainers

**[#2](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/2) Proposal contract**
- [x] Outcome, urgency, specialty, rationale, missing information and citations
- [x] Invalid combinations and invented quotes are rejected

**[#3](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/3) Groq connection and replay**
- [x] Real responses can be recorded and replayed without a key
- [x] A missing recording fails instead of inventing an answer

**[#4](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/4) Workflow that waits for the clinician**
- [x] The run pauses at a saved checkpoint and continues after a restart
- [x] Progress is streamed to the screen
- [x] One referral produces one trace, without letter text

**[#5](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/5) PDF letters**
- [x] Words are read with their position; size, page and length limits apply
- [x] A PDF without text goes to manual review

**[#6](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/6) Review screen**
- [x] Clicking a quote highlights it in the text or on the PDF
- [x] Overriding needs a reason
- [x] One end-to-end test runs in CI

## M3 Real agent

**[#18](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/18) Clinical MCP server** (done)
- [x] Read-only tools for the patient summary, medications and recent results
- [x] The patient is fixed by the address, never chosen by the model
- [x] Names, patient IDs and full dates of birth are left out
- [x] Runs from the AppHost and Compose, and is not reachable from outside

**[#19](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/19) Guideline search**
- [x] Choose a small embedding model and confirm it fits an 8 GB machine (266 MB in use while measuring)
- [x] Guidelines are split into sections and stored with pgvector
- [x] A `search_guidelines` tool returns quotable passages with their source
- [x] A test checks that each letter's expected guideline is found
- [x] A missing model file stops the server with a message that says how to get it

**[#20](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/20) Investigation step** (built, not yet tried with the real model)
- [x] The agent chooses its lookups, limited in number and time
- [x] The proposal can quote the letter, the record and the guidelines, and every quote is checked
- [x] The screen shows which source each quote comes from
- [x] The screen lists the lookups the agent made, including failed ones
- [x] Lookups reach the real clinical MCP server (integration test)
- [x] Tested with scripted answers

The real model is tried in M5, when all letters are recorded. Until then, replay mode has no answers.

**[#21](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/21) Local model option**
- [ ] An Ollama provider can be chosen by configuration
- [ ] One letter runs from start to finish with no outside AI service
- [ ] Speed, memory use and quality are measured and reported as they are

## M4 Safety

**Input screening**
- [ ] Text that a reader cannot see in a PDF is detected, such as white on white
- [ ] Instructions aimed at an AI are flagged to the clinician
- [ ] A sample PDF with hidden instructions for the demo

**Identifier masking**
- [ ] Names, phone numbers and similar are masked before text leaves for a hosted model
- [ ] Quotes still match the original letter after masking

**Red-flag rules**
- [ ] Rules in plain code for the emergencies in our fictional guidelines
- [ ] Rules can raise urgency, never lower it, and the screen says when they did
- [ ] An invalid model answer is retried once before manual review

**Audit log**
- [ ] Proposal, rule changes, decision and reason are kept and cannot be edited through the app
- [ ] The clinician can see a referral's history
- [ ] Metrics for overrides, raised urgency and failed checks

**Safety and privacy notes**
- [ ] What could go wrong, what we do about it, and what remains
- [ ] What a real product would still need: login, service authentication, GDPR and medical device assessment

## M5 Evals

**Test cases**
- [ ] Grow from 12 to 30 labelled cases: standard, missing information, conflicting records and attacks

**Runner**
- [ ] Runs every case and scores it with plain code
- [ ] Reports missed emergencies, urgency agreement, valid quotes and successful attacks

**Record real responses**
- [ ] Check that the agent's lookups work with the real model and stay within Groq's rate limit
- [ ] Run all cases once against Groq and publish the results, including failures
- [ ] Fix what fails, and record again only what changed

**Release thresholds in CI**
- [ ] CI fails on any missed emergency, invalid quote or successful attack, or below 85% urgency agreement
- [ ] CI fails when a prompt changes without a new recording

**Quality page**
- [ ] Shows the latest results against the thresholds
- [ ] Compares the hosted and local models

*Optional:* a second model that scores how well the rationale is written. It would never decide a release.

## M6 Polish
- [ ] **Agent timeline:** steps, lookups, checks, time and tokens for each referral
- [ ] **README:** architecture diagram, short screen recording and main design decisions
- [ ] **Demo script:** two minutes, including the manipulated letter
- [ ] **Final check:** a clean clone runs with only Docker, and the full test suite passes

## Decisions along the way
- Aspire is for development only; viewers use Compose ([ADR 2](adr/0002-aspire-for-development-only.md)).
- One model call replaced the planned extract and propose steps. A second step returns in #20, because Groq cannot
  combine tool use and structured output in one call.
- The search model runs inside the MCP server instead of Ollama ([ADR 3](adr/0003-guideline-search.md)).
- Live model calls wait until the agent is complete, except for one trial letter in #20.
