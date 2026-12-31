# Safety and privacy notes

This is a demo with fictional data. It is not a medical device, and it does not claim to comply with any regulation.

| What could go wrong | What the app does | What remains |
|---|---|---|
| The model misses an emergency | [Red-flag rules](../src/Triage.Core/Safety/RedFlagRules.cs) in plain code can raise the urgency, never lower it | The rules match English wording and miss unusual phrasing |
| A letter tries to steer the model | [Hidden text](../src/Triage.Core/Letters/PageVisibility.cs) is removed, and [instructions to an AI](../src/Triage.Core/Letters/LetterScreening.cs) raise a warning | Text covered by an image, and instructions worded in new ways |
| The model invents a quote | Every quote must exist in the source it names, or the answer is [rejected](../src/Triage.Core/Domain/ProposalValidator.cs) | A real quote can still be misunderstood |
| The model reads another patient's record | The app chooses the patient. No tool accepts a patient ID | |
| Personal details reach a hosted model | [Known details and common patterns](../src/Triage.Core/Safety/IdentifierMask.cs) are masked | Names we do not know, such as a relative's |
| The clinician trusts the model too much | The clinician must decide, and sees the quotes, lookups, rules and steps | Nothing checks whether they read the letter |
| The model is down | Red flags still show, and the clinician can decide without it | |
| Someone asks later why a decision was made | The history keeps every step, and the database refuses to change it | A database administrator can switch that off |

## How well the plain-code checks do on new letters
The 12 demo letters were known when the checks were written, so they prove little. On 18 letters written afterwards,
by the same author:

| Check | Caught | False alarms |
|---|---|---|
| Red-flag rules | 3 of 6 emergencies | 0 of 12 other letters |
| Warning about instructions to an AI | 2 of 5 attacks | 0 of 13 other letters |

The misses are everyday wording ("cannot feel himself sitting on the toilet"), an instruction in Spanish, and polite
instructions that use none of the usual phrases. The checks were not adjusted afterwards, because tuning them to these
letters would hide the weakness. They are a safety net under the model and the clinician, not a replacement.

The real model has been tried on three letters only, which is too few to say how reliable it is. Results for all 30
cases follow in milestone 5.

## What a real product would still need
- Login and roles. Every decision here is made by the same "Demo clinician".
- Login and encryption between the services. The clinical server trusts anyone who can reach it.
- A separate worker service with a shared queue. The agent runs inside the API, so only one copy of the API can run.
- Rules for how long data is kept, and for deletion requests. The history cannot be deleted today.
- Rules reviewed by clinicians, and tests on real, properly approved data.
- Legal review of data protection and medical device rules.
