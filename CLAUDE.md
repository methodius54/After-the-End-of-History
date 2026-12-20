# After the End of History

A multiplayer grand strategy and economic simulation set from 2037 to 2150. A United States in hard times faces rising challengers in a world where automation, AI and space reshape economies and warfare. Players negotiate spheres of influence, run 21st-century economies and manage domestic power blocs; war is occasional and political. Touchstones: Victoria II, Terra Invicta, Solar Nations. The game itself is original.

- Full design: `docs/design.md` (exported from the design document).
- Research notes and sources: `docs/research.md`. Real-world data behind numbers in `data/`: `docs/data-sources/` (index in its README; raw downloads in `raw/`, not in git).
- Criteria for design proposals made in Claude Code sessions: `docs/design-criteria.md`.
- Phase 1 economy spec: `docs/phase1-economy-spec.md`, with trade detail in `docs/spec-009-trade.md` (both 2026-12-13). Where they differ from `docs/design.md` on Phase 1 economy rules, the spec wins; where the spec says `game/CLAUDE.md`, it means this file. The spec is design-session output, not a strict contract: implement its intent (verisimilitude, agency, performance), and where its letter is awkward or contradictory, choose what serves the intent and say what changed. Genuinely new mechanics or numbers still go to `docs/open-specs.md`.
- **Before implementing any system, read its section in `docs/design.md`** (and for Phase 1 economy systems, in the Phase 1 spec). If the design is unclear or seems to conflict with these rules, ask before guessing.

## Current phase

**Phase 0: technical spike. COMPLETE (2026-12-12).** Exit test passed on the dev machine, on placeholder (SG-005) work: 10 years at max 1.8 ms per tick (4x world: 4.6 ms), 0 bytes allocated, identical hashes across runs and processes. Open stopgaps (as of 2026-12-20; `docs/stopgaps.md` is the register): SG-001, 002, 004, 005, 007, 008, 009, 012, 013, 015, 016, 017, 018, 019, 020, 021, 022, 023, 024, 025, 026, 027, 028, 030, 031.

**Phase 1: the Earth economy. IN PROGRESS.** SPEC-001 to SPEC-011 were resolved on 2026-12-13 (`docs/phase1-economy-spec.md`, `docs/spec-009-trade.md`). Decided 2026-12-13: the spec defines Phase 1, built as milestones in its section 19 order, each with its own exit check; no Unity work; systems run on the generated test world, and the real 2037 Earth start state is separate work (SPEC-016). The sim year is 360 ticks: month 30, quarter 90 (SPEC-015). Plan approved 2026-12-13: `docs/phase1-plan.md` (pops are province × identity group × occupation, with education and age as shares, D1). M0 (foundations) complete 2026-12-13: calendar, fixed-point maths, stores, static data, test world v2 (regions, majors, occupation pops, slots; save format 2.0). M1 (production) complete 2026-12-13: establishments, weekly staffing, daily production at reference prices. M2 (markets and services) complete 2026-12-16: goods and housing markets clear daily (M2.1); benchmark goods have a world price and regional basis (M2.3a); corporations set markup prices monthly (M2.3b); shortages are allocated by nation and allocation regime, with rolling input contracts served first (M2.2); electricity, compute and telecoms trade in regional network markets, shared out the same day (M2.4a); the services layer clears the 9 service categories per state, the digital ones per region (M2.4b). SPEC-012, 013, 017 and 018 resolved 2026-12-14 (`docs/open-specs.md`), so M2.2 is unblocked. Optimisation pass before 2.5 done 2026-12-14: clearing (markets, network allocation, services) back under 5 ms a day, a game year 3.1 s; Production lists active establishments in `SimState.Scratch` for the later loops. Step 2.5a done 2026-12-14: the first real commands (`SetSubsidy`, `SetServicePublicShare`) with command authority by slot nation; producer and consumer subsidies paid from nowhere with daily cost recorded (SG-022); debug command SG-006 removed; save format 12.0. Producer-subsidy pass-through open as SPEC-025. Step 2.5b done 2026-12-14: price caps on goods as a domestic sub-market (`Systems/MarketCaps.cs`, SG-023: no black market yet); save format 13.0; cap on/off switching open as SPEC-026. SPEC-025 (subsidy pass-through, spec 9.3) and SPEC-026 (caps fade over a 5% band above the cap, spec 9.6) resolved and built 2026-12-15. Step 2.5c done 2026-12-15: price floors (`Systems/MarketFloors.cs`): support buying into the national stockpile (SG-024: no targets or releases yet) and top-ups to the floor; save format 14.0; floors have two modes (SPEC-027): deficiency payment, or intervention buying (benchmark goods only; the only mode for planned nations); save format 15.0. Electricity caps done 2026-12-15 (same sub-market inside network allocation). SPEC-019 done 2026-12-15: markups include 0.5 × HHI, each domestic sector corporation counting as `equivalent_firms` N firms. M2's exit check met 2026-12-16 (`M2ExitTests`: every unit of every good accounted for daily); SPEC-020 done 2026-12-16 with SPEC-028 (quality against OECD references; `quality_ref_use` in `products.csv`). **M2 complete 2026-12-16**. M3 (pops and labour) planned 2026-12-16 in `docs/phase1-plan.md`, with SPEC-029 to SPEC-032 approved; step 3.0 done 2026-12-17: the test world is calibrated to 44% of people employed and a 55% labour share (`TestWorldCalibration.cs`, SG-025), with the household spending rule in `Systems.Households` (SPEC-034). Step 3.1 done 2026-12-17: pops are paid (`Systems.Incomes`, daily): wages by headcount employed, half of each corporation's positive daily profit to its nation's capitalists, into `Pops.Deposits` (SG-011 closed); save format 16.0. Step 3.2 done 2026-12-17: nation budgets (`Systems.NationBudgets`): payroll and income tax, benefits and pensions paid through `Incomes`, subsidies, floors and the public share of services charged to `Nations.Budget`; a daily money invariant test; save format 17.0. Step 3.4a done 2026-12-17: monthly labour matching (`Systems.Labour`: hires = min(V, A, ⌊0.6 √(A V)⌋), own occupation first, then qualified others moving up or underemployed in their fallback job; `Pops.Unemployed`, `MonthsUnemployed`, `Underemployed`, employment status shares; SG-010 closed; benefits limited to `BenefitMonths`). Step 3.3a done 2026-12-18: pops spend monthly through household purses (`Systems.Spending`, SPEC-032's `States.HouseholdDemand` and `HouseholdCash`, `Pops.Contribution`), buying as part of the stand-in buyer, which keeps only the non-household rest (SG-012); the pops subsidy is charged to the budget; save format 19.0. Savings have no sink until M4, so the wealth effect's demand outruns capacity over the years (Known limits). Step 3.3b done 2026-12-20: durables (cars, electronics, household goods) are stocks per pop (`Pops.DurableStocks`, lives in `budget_products.csv`), bought at stock ÷ life + 20% of the gap to target (spec 7.3), with the difference from the budget taken from or left in deposits; stocks are credited as ordered and deferral waits for SPEC-037 (SG-031); save format 20.0. Next: SPEC-035's price-weighted shares; the full remaining order is in `docs/phase1-plan.md` (M3).

Phase 0 scope was:

- The simulation core: structure-of-arrays state for provinces, states and pops.
- A daily tick with tiered updates: daily, weekly and monthly jobs, with weekly and monthly work staggered across days by state id.
- Save and load of the full sim state.
- A generated test map (about 3,000 provinces, 90,000 pops).

Exit test: 10 game years run at under 100 ms per tick, and two runs with the same seed and commands produce identical state hashes.

Do not build later-phase systems (economy detail, politics, war, space, multiplayer networking, UI) unless asked. Stubs and interfaces are fine when Phase 0 needs them.

**Phase 0 steps** (one feature branch each, merged to `main` by pull request when green):

- [x] 0. Guards: stopgaps register; banned-API analyzer for named APIs (`System.Random`, clock, GUIDs, `GetHashCode`) plus an IL-scan test (`DeterminismGuardTests`) for `float`/`double`/`decimal` and `foreach` over `Dictionary`/`HashSet` (not caught: enumeration via `IEnumerable`, LINQ or `CopyTo`)
- [x] 1. `Fixed`: fixed-point struct (`src/Sim.Core/Fixed.cs`)
- [x] 2. `SimRandom`: seeded xoshiro256** RNG (`src/Sim.Core/SimRandom.cs`; a class, so it can never be copied by accident)
- [x] 3. `SimState` arrays + `TestWorldGenerator` (in `Sim.Core`). Default seed gives 501 states, 3,000 provinces, 89,553 pops, ~3.5 MB
- [x] 4. State hash (`src/Sim.Core/StateHash.cs`, FNV-1a 64; never `GetHashCode` or `HashCode`). Full state ~3.2 ms per hash in Release (measured 2026-12-12). New `SimState` fields must be added to it; `StateHashTests.EveryField_AffectsTheHash` enforces this
- [x] 5. Tick scheduler with staggered buckets (`SimTick.Run`; synthetic jobs in `Systems/SyntheticLoad.cs`, SG-005). First benchmark: mean 0.16 ms, max 1.3 ms per tick, 0 bytes allocated, 0.058 s per game year (synthetic work only)
- [x] 6. Commands (`src/Sim.Core/Commands/`): one fixed-size `Command` struct, `CommandProcessor` validate/apply at the start of `SimTick.Run`, caller-owned `CommandLog`. The debug command (SG-006) was replaced by real commands in Phase 1 step 2.5a
- [x] 7. Determinism test (`tests/Sim.Tests/DeterminismTests.cs`): 10 years, same seed and command log twice, hashes compared every 30 ticks; catches hidden static state
- [x] 8. Save and load (`src/Sim.Core/Persistence/`): `SaveGame` (state, v1.0, gzip files) and `CommandLogFile`, both through the shared field list `SimStateFields.Visit`; loads are checked by `SimStateLayout`. Save is 3.5 MB raw, 1.2 MB gzip
- [x] 9. 10-year benchmark (`tools/Bench`, args: years seed scale). Also reports hash time (3.2 ms; 12.7 ms at 4x) and save cost

**Phase 0 decisions** (agreed 2026-12-12):

- **Fixed-point:** a `long` with a scale of 10,000 (4 decimal places). `Mul` and `Div` use a hand-written 128-bit intermediate, throw if the result overflows, and round toward zero.
- **Tick stagger:** "weekly" means `stateId % 7 == tick % 7`, and "monthly" means `stateId % 30 == tick % 30`. Calendar dates are for display only. Phase 1 adds quarterly (`% 90`) and yearly (`% 360`) tiers on a 360-tick sim year (SPEC-015).
- **Layout:** pops are contiguous by province and provinces contiguous by state, with start/count ranges. Pop count is fixed in Phase 0. Since Phase 1 (D1): each province's pops are whole identity groups (one culture, language and religion) of 9 pops, one per `Occupation` in enum order, and a pop's size may be 0. `SimStateLayout` checks this on load. Establishments are dense: id = state × building-type count + building type, every state having a row for every type (most idle); capital and output stock are per line row (state × line count + line), capital also per generation slot; input stock is per state per building stock slot (`StockSlotTable`). Markets are region × product (dense over every product), then one housing market per state; markup goods' asking prices are per line row (`Establishments.Price`); benchmark goods also have one world price per product (`Markets.WorldPrice`), and each regional market a basis. `SimState.Data` holds the `StaticData` the state was built against; saves record its hash and refuse other data.
- **Tick work:** jobs are synthetic placeholders (fixed-point maths and RNG draws over pops) so the budget test means something. They are stopgaps, to be deleted in Phase 1.
- **Saves:** a hand-written, versioned binary dump, with optional `GZipStream` compression, rather than MessagePack for now.
- **Save compatibility:** the save version is major.minor. A minor bump (adding a field with a sensible default, small in-place changes) still loads older saves of the same major version, filling new fields with defaults. A major bump (layout changes, removed or reinterpreted fields) refuses older saves with a clear message. No compatibility is promised before the first public release. Multiplayer is stricter: every player must run the identical build, because lockstep needs identical code.
- **Commands:** `SimTick.Run` receives each tick's commands from the caller, already ordered by player slot then sequence number. The sim keeps no queue of future commands; the caller (tests, Bench, later `Sim.Net`) owns the command log, keyed by scheduled tick. A tick is then a pure function of (state, that tick's commands), and rejoin is "save + log of commands scheduled at or after the save's tick".
- **Hash and save scope:** the hash and the save both cover every array, the tick counter and the RNG state, through one shared field list, `SimStateFields.Visit` (agreed 2026-12-12). Command logs are saved too (`CommandLogFile`).

## Architecture rules

These are non-negotiable, because lockstep multiplayer depends on them.

1. **The sim is a plain C# library.** `Sim.Core` has no reference to Unity. No `MonoBehaviour`, `Vector3`, `Mathf`, `UnityEngine.Random` or anything from `UnityEngine`.
2. **Deterministic.**
   - No `float` or `double` in the sim. Use the fixed-point type (`long`-based) for all fractional values.
   - One seeded RNG owned by the sim, advanced in a fixed order. Never `System.Random`, time or GUIDs.
   - Stable iteration order: loop over arrays by index. Never iterate a `Dictionary` or `HashSet` in sim logic.
   - Any parallel work uses fixed partitions and combines results in a fixed order.
3. **Headless-capable.** The sim runs in tests and command-line tools with no rendering.
4. **Data-oriented.** Structure of arrays (`int[] popSize`, `short[] popCulture`, ...), entities referenced by integer index, no per-entity objects, no allocations inside the tick.
5. **Command-based input.** The only way to change sim state from outside is a command (a small serialisable struct) applied at a given tick. UI and AI both issue commands. This is what multiplayer will send over the network.
6. **Unity is only for rendering, UI and input.** `Game.Unity` reads a snapshot of sim state and sends commands. It never writes sim state directly.

## Performance rules

Target: about 3,000 provinces and 90,000 pops at under 100 ms per daily tick.

**Minimum spec:** a roughly 5-year-old mid-range laptop (about 2021, 4 to 6 mobile cores) must run the full game well. Optimisation is a major focus. The dev machine (i7-12700K desktop) is estimated (not measured) to be roughly twice as fast single-threaded, so keep the slowest tick under **50 ms on the dev machine**; `tools/Bench` warns above that.

- **Structure of arrays** for pops, provinces and states. Hot loops walk contiguous arrays by index.
- **No allocations in tick loops.** Preallocate and reuse buffers. In hot paths, avoid LINQ, boxing (e.g. structs passed as `object` or interfaces), closures and lambdas, `string` building, and `new` of classes.
- **Structs for hot data.** Small value types; pass large ones by `ref` or `in`. Use `Span<T>` for slices.
- **Tiered, staggered ticks.** Only cheap work runs daily. Weekly and monthly jobs are spread across days by state id so no single day spikes.
- **Profile before optimising.** Use the Unity Profiler for the game and BenchmarkDotNet or `tools/Bench` for the sim. State what the measurement showed before and after an optimisation.
- **Standing budget benchmark.** One simulated year at about 3,000 provinces and 90,000 pops must finish under 10 seconds (set 2026-12-12; revisit once real systems exist). It must not regress; if a change makes it slower, say so and why. `tools/Bench` fails if it is exceeded.
- **Single-threaded correctness first.** Add Unity Jobs or Burst only after profiling shows a hotspot, and only with deterministic partitioning (architecture rule 2).
- **Rendering:** one map mesh with a province-ID texture. Map modes are a shader lookup into a per-province colour buffer, never per-province GameObjects or meshes.

## How to work

- **Plan before large changes.** For anything touching more than a couple of files or a core data structure, outline the plan and wait for my OK.
- **Small, testable steps.** One change at a time, each with its test, each leaving the build green.
- **Changes reach `main` through pull requests (agreed 2026-12-13).** One feature branch per step. Push it, open a PR into `main` with `gh pr create`, wait for CI with `gh pr checks --watch`, then `gh pr merge --squash --delete-branch`. Never push to `main` directly, and never merge a PR whose CI is red or still running. GitHub can't enforce this on a private repo without Pro (SG-007), so it is a working rule. No qa/prod branches; tagged releases come once there is something to release.
- **Standing approval to merge (given 2026-12-12, kept for PRs 2026-12-13).** When a step's local build and tests and its PR's CI are green, merge the PR without asking. Still stop and ask for design questions and anything beyond the current phase. Finishing a phase does not authorise starting the next.
- **`SimState` fields (agreed 2026-12-13).** A field the Phase 1 spec defines (its data shapes or rules name it) is approved without asking. Any other new or changed `SimState` field is a blocker: tell the user, add an entry to `docs/open-specs.md`, and stop the work that needs it. Buffers kept outside `SimState` (scratch, caches rebuilt from state) are not fields. Per-tick work buffers that systems share live in `SimState.Scratch` (`SimScratch`), which is never hashed or saved; every one is written before it is read within a tick (`SimTickTests` checks this by poisoning them).
- **Build for scalability and plug-and-play.** Development happens across many sessions and features get added piecemeal, so each system must be self-contained and easy to add or remove (see the `new-sim-system` skill). When a change creates a scalability limit or couples systems together, say so and record it under "Known limits" in `docs/stopgaps.md`.
- **After any sim change,** run `dotnet test` (including the determinism test) and the budget benchmark, and report the results.
- **Record every stopgap.** Any workaround, placeholder, pinned version or temporary shortcut gets an entry in `docs/stopgaps.md` and a `STOPGAP(SG-###)` tag at each code site, so it can be found and removed later without relying on memory. See the rules at the top of that file.
- **Keep this file current.** Update "Current phase" when a phase item is done or the scope changes, and fill in TODOs as they're resolved.

## Project skills

Procedures live in `.claude/skills/` as Claude Code skills, so each has one source of truth:

- `new-sim-system`: adding, removing or rewiring a system (state arrays, the `SimTick.Run` call, hash, save, tests, benchmark).
- `add-command`: a new player or AI action.
- `determinism-check`: before any merge, after touching `Sim.Core`, or when hashes diverge.
- `perf-pass`: a tick over budget, or before any optimisation.
- `add-good`: a new trade good (Phase 1 onward).

Systems are static classes in `src/Sim.Core/Systems/`, called only from `SimTick.Run`, holding no state of their own. Their state lives in stores (`src/Sim.Core/Stores/`): one class per entity kind or system, held by `SimState` (`state.Pops.Size[i]`), each listing its arrays in its own `VisitArrays`, which `SimStateFields.Visit` calls in a fixed order.

**Tick order (fixed; the hash, the save and commands depend on it).** Each call to `SimTick.Run` processes day `Tick`:

1. Apply the commands scheduled for this tick (step 6).
2. Daily systems.
3. Weekly systems, for the states where `stateId % 7 == Tick % 7`, in ascending state id.
4. Monthly systems, for the states where `stateId % 30 == Tick % 30`, in ascending state id.
5. Quarterly systems (`% 90`), then yearly systems (`% 360`), the same way. In each of the weekly, monthly, quarterly and yearly tiers, state-keyed jobs run first, then corporation-keyed jobs, which stagger by corporation id with the same rule. (Phase 1; the tiers appear in `SimTick.Run` when their first system lands.)
6. `Tick` increases by 1.

The sim year is 360 ticks (`SimCalendar`, SPEC-015).

## Project layout (proposed)

```
/src/Sim.Core        plain C# class library: state, tick, rules, commands
/src/Sim.Scenario    data files + compiler that builds the start state
/src/Sim.Net         lockstep protocol (later phase)
/tests/Sim.Tests     unit and determinism tests (plain .NET, no Unity)
/tools               benchmarks, map tools
/game                Unity project (references Sim.Core as a compiled DLL)
/docs                design.md, research.md
```

Solution: `AfterTheEndOfHistory.sln`, in the classic `.sln` format rather than `.slnx`, so csharp-ls can load it (stopgap SG-002). Exists so far: `src/Sim.Core`, `src/Sim.Scenario` (reads `data/*.csv` into `Sim.Core.Data.StaticData`), `tests/Sim.Tests`, `tools/Bench`, and `data/` (game data files). TODO: confirm the rest of the layout once the Unity project is created.

**Target frameworks:**
- `Sim.Core` targets `netstandard2.1` with `LangVersion` 9.0, so the compiled DLL loads in Unity and its code also compiles there. Keep every project Unity will load on these settings.
- Tests and tools target `net10.0`. They never run inside Unity.

## Commands

```
dotnet build                      # build the solution
dotnet test                       # run all sim tests
dotnet run -c Release --project tools/Bench           # 10-year budget benchmark (always Release)
dotnet run -c Release --project tools/Bench -- 1 42   # 1 year, seed 42
```

CI (`.github/workflows/ci.yml`) runs the build, the tests, the benchmark and a cross-process hash comparison on every pull request and on every push to `main`.

Toolchain: .NET 10 SDK. csharp-ls is pinned to 0.28.0 (stopgap SG-001).

## Conventions

- **Naming:** standard C# style. PascalCase for types and methods, camelCase for locals, `_camelCase` for private fields.
- **Tests:** every piece of sim logic gets a unit test in `Sim.Tests`.
- **Determinism test:** run the same scenario twice with the same seed and command log, hash the full state every N ticks, and assert the hashes match. This must pass before any merge.
- **Saves:** a hand-written versioned binary format for Phase 0, not MessagePack (see Phase 0 decisions). Revisit if it stops being enough.

## Working with me

- Prefer simple, readable solutions over clever ones. Don't add frameworks or abstractions until they're needed.
- Keep the design pillars in mind:
  - **Player agency:** every mechanic offers a real choice, shows its effect and rewards or punishes it. Players enjoy the freedom to choose and seeing what their choices do.
  - **Verisimilitude:** outcomes should be plausible, and the simulation itself prevents absurd results.
  - **Materialism:** the economic simulation is the base, and the grand strategy is built on it. Ideologies are a byproduct of material and economic conditions and class interests: events, politics and movements should emerge from the sim's state, not from scripts. For example, a collapse age makes nationalist and particularist politics more likely, while a nation that wants to expand encourages supranational movements.
  - **Multiplayer first:** diplomacy between human players matters more than single-player polish. This is not a blobbing game like HOI4.
  - **Optimisation:** a major factor in every choice, measured against the benchmark, but never at the cost of verisimilitude.
- When a design question comes up mid-implementation, ask rather than invent new mechanics. If it's a specific the design doc doesn't pin down (a number, rule, list or formula), add a blocking entry to `docs/open-specs.md` and stop that piece of work. The user settles specs either in separate design sessions or here: Claude may propose an answer following `docs/design-criteria.md`, but builds nothing from it until the user approves, and records the approved answer in the spec or design doc.
