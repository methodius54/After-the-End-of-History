---
name: determinism-check
description: Use before any merge, after touching Sim.Core, or when hashes diverge. Runs same-seed replays, scans for nondeterminism hazards, and bisects the first diverging tick.
---

# Determinism check

1. Static scan of `src/Sim.Core` (report file:line for each hit):
   - `float`, `double`, `Math.` on floating types, `decimal`
   - `System.Random`, `DateTime`, `Stopwatch`, `Guid`, `Environment.TickCount`
   - `foreach` over `Dictionary`, `HashSet`, `ConcurrentDictionary`
   - `using UnityEngine`
   - `Parallel.For` or tasks without fixed partitions
   - `GetHashCode()` used for ordering or hashing state
2. Run the determinism test: same seed and command log, twice, hash full state every N ticks (default 30), for at least 2 game years.
3. Also run once with a save/load in the middle; the hash after load must match the uninterrupted run.
4. If hashes differ: bisect to the first diverging tick, then dump and diff the state arrays at that tick to name the field and system.
5. Report: pass/fail, ticks run, the first diverging tick and field if any, and the suspected cause.
6. Never "fix" a failure by removing a field from the hash or loosening the test.
