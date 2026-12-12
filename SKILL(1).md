---
name: perf-pass
description: Use when the tick is over budget or before optimising anything in Sim.Core. Measures first, finds the hot system, proposes and verifies one change at a time.
---

# Performance pass

Budget: under 100 ms per tick on the 3,000-province, 90,000-pop test map, worst day of the tier cycle.

1. Baseline: run `dotnet run -c Release --project tools/Bench`. Record mean, p99 and worst tick, plus per-system timings and allocations (GC count must be 0 during the run).
2. Find the hot spot from the numbers, not by guessing. Use BenchmarkDotNet for a micro-benchmark of the suspect job if needed.
3. Propose one change at a time, explained for a Java developer (e.g. structs vs classes, `Span<T>`, bounds-check elimination, cache-friendly loops, moving monthly work to staggered days).
4. Apply it, then re-run the benchmark and `determinism-check`. Keep the change only if it is faster and still deterministic.
5. Report a before/after table. Prefer readable code: reject a change that gains under 5% but makes code much harder to follow, unless the user asks.
