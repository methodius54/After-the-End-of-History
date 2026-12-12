---
name: add-good
description: Use when adding a trade good or strategic resource (e.g. chips, rare earths, tritium) to the economy data and sim. Phase 1 onward.
---

# Add a good

Goods arrive in Phase 1 with `src/Sim.Scenario`, the scenario data and its compiler. If that project doesn't exist yet, stop and tell the user this skill needs it.

1. **Design.** Find the good in `docs/design.md`: category, era, strategic flag, which buildings produce and consume it. Ask the user if any of these is missing. Done when every one is answered.
2. **Definition.** Add it to the scenario data in `src/Sim.Scenario`: id, name key, category, base price as a `Fixed` value, strategic flag, unlocking tech or era.
3. **Id.** Goods are referenced by integer index. Append the new good at the end, so saves and command logs stay valid.
4. **Producers and consumers.** Add building inputs and outputs and pop needs tiers in data, not code.
5. **Compile.** Rebuild the scenario. Done when the compiler's validation passes: no unknown ids, and no good with zero producers unless it's flagged as not yet available.
6. **Tests:** the scenario compiles, and a small market test shows supply, demand and price respond to the new good. Then run the `determinism-check` skill.
7. **Follow-ups.** List any map mode or UI it needs for the user. Build those only if asked.
