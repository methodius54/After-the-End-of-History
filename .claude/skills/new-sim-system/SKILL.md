---
name: new-sim-system
description: Use when adding, removing or rewiring a simulation system or tick job in Sim.Core (e.g. pop growth, market clearing, migration). Covers state arrays, the tick call, hash, save, tests and benchmark.
---

# Add a simulation system

A system is one static class in its own file under `src/Sim.Core/Systems/`, e.g. `Systems/Migration.cs`. It owns no state: everything persistent lives in `SimState`. `SimTick.Run` (`src/Sim.Core/SimTick.cs`) is the only place systems are called. The architecture rules and the tick order are in `CLAUDE.md`; `dotnet test` enforces the determinism rules (banned-API analyzer plus the IL scan in `DeterminismGuardTests`).

1. **Design.** Read the system's section in `docs/design.md`. If it is missing or unclear, stop and ask the user. Done when every rule the system applies traces to a sentence in the design doc or an answer from the user.
2. **Tier.** Choose daily, weekly or monthly. Weekly and monthly entry points take `(SimState state, int stateId)` and loop that state's pops via `StatePopStart`/`StatePopCount`.
3. **Data.** Propose the new `SimState` arrays (name, element type, entity) and get the user's OK: this is a layout change. Then add the declaration, the allocation, and a comment naming this system as the writer. Fractional values are `Fixed[]`; references to other entities are `int[]` indices.
4. **Field list.** Add one `visitor.Array(...)` line per array to `SimStateFields.Visit`, at the end of its entity's group. The hash, the save and the load all follow from it. Bump `SaveGame.MajorVersion` (or the minor version, if `SaveGame.Read` can fill a default for older saves). Done when `SaveTests.Visit_CoversEverySimStateField`, `StateHashTests.EveryField_AffectsTheHash` and the save round-trip tests pass.
5. **Job.** Write the job as tight loops over arrays by index, drawing randomness only from `state.Random`. Preallocate any buffer in `SimState`, or overwrite it fully before reading. Done when `SimTickTests.Run_AllocatesNothing` still passes.
6. **Wire it in.** Add one call line in the daily, weekly or monthly section of `SimTick.Run`, in the position the design implies relative to the other systems.
7. **Tests.** Write `tests/Sim.Tests/Systems/<Name>Tests.cs`: unit tests of each rule on a tiny world (`TestWorldGenerator.Generate` with a small `TestWorldConfig`), plus a 10-year run that stays in range. Then run the `determinism-check` skill.
8. **Benchmark.** Run `dotnet run -c Release --project tools/Bench` before and after, and report mean, p99 and max tick time and allocated bytes. Say so if the system made a tick slower, and why.
9. **Record.** Log any placeholder or workaround in `docs/stopgaps.md` with `STOPGAP(SG-###)` tags, and any new scalability limit under "Known limits". Tick the item in `CLAUDE.md`'s phase list if it has one.
10. **Report.** Tell the user what was added, the C# features in it that differ from Java, and any open design questions.

**Removing a system** is the same list in reverse: call line, job, tests, `SimStateFields.Visit` lines (bump the save version), `SimState` arrays, stopgap entries.
