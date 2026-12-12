---
name: perf-pass
description: Use when a tick is over budget, the benchmark regressed, or before optimising anything in Sim.Core. Measures first, finds the hot system, then proposes and verifies one change at a time.
---

# Performance pass

Budget: every tick under 100 ms on the default test world (3,000 provinces, ~90,000 pops), including the worst day of the weekly and monthly cycle.

1. **Baseline.** Run `dotnet run -c Release --project tools/Bench`. Record mean, p99 and max tick time, the slowest tick number, allocated bytes (must be 0), and bucket load. If the slowdown needs per-system numbers, add a timing breakdown to Bench (Bench may use `Stopwatch`; `Sim.Core` may not). Done when the numbers are written down.
2. **Find the hot spot** from the numbers. For a suspect loop, write a focused micro-benchmark (BenchmarkDotNet, added to `tools/` only if needed). Done when one system or loop is named with the measurement that implicates it.
3. **Propose one change,** explained for a Java developer (e.g. structs vs classes, `Span<T>`, bounds-check elimination, cache-friendly loop order, moving work to a staggered tier). Ask the user before changing the `SimState` layout or the tier a system runs in.
4. **Apply and verify.** Re-run the benchmark and the `determinism-check` skill. Keep the change only if it's measurably faster and still deterministic.
5. **Report** a before/after table. Prefer readable code: drop a change that gains under 5% but makes the code much harder to follow, unless the user asks for it.
