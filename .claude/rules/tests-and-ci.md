---
paths:
  - "unity/Tests~/**"
  - ".github/workflows/**"
  - "tools/**"
---
# Tests, CI and tools
- `node prepare-models.mjs` before tests; stale models fake results (L001).
- Dispatch one build and wait: the queue keeps only one pending run (L005). One watch per run, 10 minutes apart (L407).
- When a gate passes, read what it measured, not only its verdict (L016, L128, L460).
- A check that compares two regions or two builds measures its own baseline in the same frame (L433, L435).
- Speed checks on CI are relative, never absolute times (L041, L096).
- On a red PR, first see which event and which base the failing run used (L385).
- A changed hero gate is scored on the labelled cases first: `tools/release/gate-eval/README.md` (L217).
- Scripts that write C# use raw strings; compile straight after (L054).
- A green main run can still publish no APK. Check the release before announcing a build (L024).
