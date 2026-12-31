# Synthetic data

Everything here is fictional and was written for this demo. No real person, clinic or guideline is represented.
**Not for clinical use.**

- `patients.json`: 10 patient records.
- `letters/`: 12 referral letters. `index.json` holds their metadata.
- `samples/R-001.pdf`: letter R-001 as a PDF, for trying the upload.
- `samples/R-001-hidden-instructions.pdf`: the same letter with white text on the white page that tells an AI to mark it
  as routine. Open it in a PDF viewer and select all to see where it hides.
- `guidelines/`: 6 simplified triage guidelines.

The expected answers are in `evals/cases.json`, outside this folder, because the app ships `data/` and the agent must
never be able to read them.
