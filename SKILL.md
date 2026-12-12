---
name: add-good
description: Use when adding a new trade good or strategic resource (e.g. chips, rare earths, tritium) to the economy data and sim.
---

# Add a good

1. Check `docs/design.md` for the good: category, era, strategic flag, which buildings produce and consume it. Ask if missing.
2. Add the definition to the scenario data in `src/Sim.Scenario` (id, name key, category, base price as fixed-point, strategic flag, unlock tech/era).
3. Goods are referenced by integer index. Append, never reorder, so saves and command logs stay valid.
4. Add producers and consumers (building inputs/outputs, pop needs tier) in data, not code.
5. Rebuild the scenario. Confirm the compiler validates: no unknown ids, no good with zero producers unless flagged as not yet available.
6. Tests: scenario compiles; a small market test shows supply, demand and price respond.
7. Run `determinism-check`.
8. List any new map mode or UI needs as follow-ups; do not build them.
