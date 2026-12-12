---
name: determinism-check
description: Use before any merge, after touching Sim.Core, or when state hashes diverge between runs or machines. Runs the guard and replay tests, scans for hazards the tests miss, and bisects to the first diverging tick.
---

# Determinism check

1. **Automated guards.** Run `dotnet test`. This covers the banned-API analyzer (`System.Random`, clock time, GUIDs, `GetHashCode`, `HashCode`), the IL scan (`float`, `double`, `decimal`, `foreach` over `Dictionary`/`HashSet`), the Unity-reference test, and the replay tests below. Done when every test passes.
2. **Manual scan** of `src/Sim.Core` for what the guards can't see. Report file:line for each hit:
   - a `Dictionary` or `HashSet` enumerated indirectly: through `IEnumerable<T>`, LINQ, `CopyTo`, or passed to a constructor such as `new List<T>(dictionary)`
   - `ConcurrentDictionary` or any other unordered collection
   - `Parallel.For`, `Task`, threads, or any parallel work without fixed partitions combined in a fixed order
   - `using UnityEngine`
   - state kept outside `SimState` that a later tick reads (static fields, caches in systems)

   Done when every file in `src/Sim.Core` has been read for these, not just searched.
3. **Replay.** Two tests in `dotnet test` cover this. `DeterminismTests.SameSeedAndCommands_GiveIdenticalHashesForTenYears` runs the same seed and command log twice, hashing the full state every 30 ticks for 10 game years. `SaveTests.SaveLoadAndContinue_MatchesUninterruptedRun` saves mid-run, loads, continues, and checks the final hash against an uninterrupted run. Done when both pass.
4. **Cross-process.** Run `dotnet run -c Release --project tools/Bench` twice and compare the "Final state hash" lines. They must be identical: this catches per-process randomness that a single test process can't.
5. **If hashes differ,** bisect to the first diverging tick: hash both runs after every tick from the last matching checkpoint. At that tick, diff each `SimState` array element by element to name the field, then the system that writes it (named in its `SimState` comment).
6. **Report:** pass or fail, ticks run, and for a failure the first diverging tick, the field, and the suspected cause.

A failure is fixed in the sim code. The hash, the field list and the tests stay as strict as they are.
