# Backlog

**Now:** milestone 5, evals. **Next task:** run the evals with the real model, when Groq's limits allow. Work that needs no model can go first.

| Milestone | What you can do when it is finished | Tasks done | Status |
|---|---|---|---|
| [M1 Skeleton](#m1-skeleton) | Browse fictional letters in a running app | 4 of 4 | Done |
| [M2 Thin slice](#m2-thin-slice) | Upload a letter, get a proposal, check its quotes, decide | 6 of 6 | Done |
| [M3 Real agent](#m3-real-agent) | Watch the agent use the patient record and guidelines | 3 of 3 | Done, not yet tried with the real model |
| [M4 Safety](#m4-safety) | See a manipulated letter get caught | 5 of 5 | Done, not yet tried with the real model |
| [M5 Evals](#m5-evals) | See how reliable the agent is, with numbers | 0 of 5 | **In progress** |
| [M6 Polish](#m6-polish) | Show it to someone in two minutes | 2 of 6 | **In progress** |

A box is ticked only when the item is built and tested. Steps for M4 to M6 may change as we learn from M3.

## How the flow grows

| Step | Today | When finished |
|---|---|---|
| Read the letter | Text or PDF; removes hidden text and flags instructions to an AI; masks names and similar for the model | Same |
| Look things up | Patient record and guidelines, chosen by the agent | Same |
| Propose | From the letter and what was looked up | Same |
| Check | Format is valid, every quote exists in its source, and red-flag rules can only raise urgency | Same |
| Decide | Clinician approves or overrides, and every step is kept in a history | Same |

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

**[#20](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/20) Investigation step**
- [x] The agent chooses its lookups, limited in number and time
- [x] The proposal can quote the letter, the record and the guidelines, and every quote is checked
- [x] The screen shows which source each quote comes from
- [x] The screen lists the lookups the agent made, including failed ones
- [x] Lookups reach the real clinical MCP server (integration test)
- [x] Tested with scripted answers

The real model is tried in M5, when all letters are recorded. Until then, replay mode has no answers.

## M4 Safety

**[#26](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/26) Input screening**
- [x] Text that a reader cannot see in a PDF is detected, such as white on white, and is not given to the model
- [x] Instructions aimed at an AI are flagged to the clinician
- [x] A sample PDF with hidden instructions for the demo

**[#27](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/27) Identifier masking**
- [x] Names, phone numbers and similar are masked before text leaves for a hosted model. Names we do not know can slip through
- [x] Quotes still match the original letter after masking

**[#28](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/28) Red-flag rules**
- [x] Rules in plain code for the emergencies in our fictional guidelines
- [x] Rules can raise urgency, never lower it, and the screen says when they did
- [x] Red flags show even when the model is slow or down
- [x] An invalid model answer is retried once before manual review

**[#29](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/29) Audit log**
- [x] Proposal, rule changes, decision and reason are kept, and the database refuses to change them
- [x] The clinician can see a referral's history
- [x] Metrics for overrides, raised urgency and failed checks

**[#30](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/30) Safety and privacy notes**
- [x] What could go wrong, what we do about it, and what remains
- [x] What a real product would still need, kept short because this is a demo

## M5 Evals

**Test cases**
- [x] Grow from 12 to 30 labelled cases: standard, missing information, conflicting records and attacks

**Runner**
- [x] Scores every case with plain code (tested with scripted answers)
- [x] Runs cases against the real clinical server, and stops early when the model keeps refusing
- [x] Reports missed emergencies, urgency agreement, valid quotes and successful attacks

**Record real responses**
- [x] Try three letters live. All three urgencies were right, but the model made one lookup per turn and never reached
  the guidelines, so the three patient lookups became one
- [ ] Check that the model now reaches the guidelines, and that pausing between letters keeps us within Groq's limits
- [ ] Run all cases once against Groq and publish the results, including failures
- [ ] Fix what fails, and record again only what changed

**Release thresholds in CI**
- [ ] CI fails on any missed emergency, invalid quote or successful attack, or below 85% urgency agreement
- [ ] CI fails when a prompt changes without a new recording

**Quality page**
- [ ] Shows the latest results against the thresholds

*Optional:* a second model that scores how well the rationale is written. It would never decide a release.

## M6 Polish

**[#21](https://github.com/enriquemartinez-emc/referral-triage-copilot/issues/21) Local model option** (moved from M3, so the evals can judge it)
- [ ] Choose a small server: check llama.cpp first, because the Ollama image alone is 3.5 GB
- [ ] A local model can be chosen by configuration
- [ ] One letter runs from start to finish with no outside AI service
- [ ] Speed, memory use and quality are measured, and compared with the hosted model on the quality page

**Presentation**
- [x] **Agent timeline:** steps, lookups, checks, time and tokens for each referral
- [x] **README:** architecture diagram and main design decisions
- [ ] **Screen recording:** short, in the README. Waits for real answers from M5
- [ ] **Demo script:** [written](demo.md), two minutes, including the manipulated letter. Still to be rehearsed with the real model
- [ ] **Final check:** a clean clone runs with only Docker, and the full test suite passes

## Decisions along the way
- Aspire is for development only; viewers use Compose ([ADR 2](adr/0002-aspire-for-development-only.md)).
- One model call replaced the planned extract and propose steps. #20 added a separate lookup step, because Groq cannot
  combine tool use and structured output in one call.
- The search model runs inside the MCP server instead of Ollama ([ADR 3](adr/0003-guideline-search.md)).
- Live model calls wait until M5, because safety work will change the prompts again.
