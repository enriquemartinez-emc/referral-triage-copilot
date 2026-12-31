# 3. Guideline search with a small model inside the MCP server

Status: accepted

## Context
The agent needs to find the right guideline by meaning. The plan was to use Ollama for the vectors. Its Docker image is a
3.5 GB download, which every viewer and every CI run would pay for.

## Decision
- Run bge-small-en-v1.5 (133 MB, MIT license) inside the MCP server with ONNX Runtime.
- Match on guideline sections, stored with pgvector, but return the two best guidelines in full. A section on its own
  could hide the emergency criteria next to it.
- Compare every row instead of using a vector index. It is exact, and fast at this size.

## Evidence
Measured on our 12 fictional letters:

| Search text | Expected guideline first | In the top two |
|---|---|---|
| Whole letter | 12 of 12 | 12 of 12 |
| Subject line only | 11 of 12 | 12 of 12 |

This is a small set that we wrote ourselves, so it shows that the search works here, not how it would do on real
guidelines.

## Consequences
- Six short guidelines would also fit in the prompt. The search is here because real collections do not.
- The model file is not in the repository. A script downloads a fixed version and checks it.
- The search always returns something, even when no guideline fits. The agent must judge whether it applies.
