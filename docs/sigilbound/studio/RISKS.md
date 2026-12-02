# Risks

| Risk | Likelihood | Impact | Early signal / catch | Owner |
|---|---|---|---|---|
| Session sandbox cuts long test runs | happening | merges blocked | `run-gates.ps1 -Diagnose`; CI checks as the gate | technical-director |
| Hero model faults reach testers | medium | pillar 2 | tear detector in smoke tour; character-td review | art-director |
| APK over the 190 MB gate (maps, LOD2) | medium | release blocked | ApkSizeTests; 180 MB warning | technical-director |
| Economy changes break pacing | medium | pillar 4 | `-- campaign 200`, `-- roles`, retention-econ sims | economy-designer |
| Play policy / privacy gaps at submission | medium | store rejection | store-legal check before each store build | store-legal |
| Agent sprawl costs context and usage | low | slower sessions | only roles in ORG.md installed; short descriptions | Studio Director |
| Fable principal bill | low | usage credits | trigger points only | Studio Director |
