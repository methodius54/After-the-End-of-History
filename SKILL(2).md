---
name: new-sim-system
description: Use when adding a new simulation system or tick job to Sim.Core (e.g. pop growth, market clearing, migration). Scaffolds the SoA state, tick job, tests and benchmark hook.
---

# Add a simulation system

1. Read the system's section in `docs/design.md`. If it is missing or unclear, stop and ask. Do not invent mechanics.
2. Decide the tier: daily, weekly or monthly. Weekly and monthly work is staggered across days by state id.
3. State: add structure-of-arrays fields to the owning state class (`int[]`, `short[]`, fixed-point `long[]`). No per-entity objects. Size arrays at load time.
4. Job: a static method or struct that loops arrays by index. Rules:
   - No `float`/`double`, no `UnityEngine`, no `System.Random`, no `DateTime`, no LINQ in the tick.
   - No allocations in the tick (no `new`, no closures, no `foreach` over interfaces).
   - Never iterate a `Dictionary`/`HashSet`.
   - Randomness only from the sim RNG, in a fixed order.
5. Register the job in the tick scheduler at the chosen tier.
6. Include the new arrays in the save format and the state hash. Bump the save version.
7. Tests in `tests/Sim.Tests`:
   - Unit tests for the rule on a tiny hand-built state.
   - Run the `determinism-check` skill.
8. Run the headless benchmark and report ms/tick before and after.
9. Summarise for the user: what was added, any C# features that differ from Java, and open design questions.
