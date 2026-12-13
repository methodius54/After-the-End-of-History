# Phase 1 plan: the Earth economy

**Status: draft, waiting for the user's OK (2026-12-13).** No Phase 1 code is written until this plan is approved.

The rules come from `docs/phase1-economy-spec.md` (the spec) and `docs/spec-009-trade.md`. The milestones follow the spec's build order (section 19). Each milestone is several small PRs (one per numbered step), each with its tests, each keeping the determinism test and the budget benchmark green. Decided already: everything runs on the generated test world (SPEC-016), the sim year is 360 ticks (SPEC-015), and fields the spec defines are approved (CLAUDE.md).

## Decisions this plan needs

These are layout and structure choices the spec leaves to implementation. Each has a recommendation; approving the plan approves the recommendation unless you say otherwise.

**D1. Pop layout.** The spec's pops move between occupations and education levels (retraining, mobility, education outcomes), are born and die, and belong to a state (`Pop.State`). Phase 0 has a fixed pop count, with pops contiguous by province.
*Recommendation:* a **fixed grid of pop slots**: one pop per (state, culture group, occupation, valid education level). A slot's size can be zero. People change occupation or education by moving size (and their per-head deposits, fund units and debts) between slots, so the layout never changes and no pops are created mid-game. Valid combinations: farmers, labourers, service workers and capitalists at any of 4 levels; skilled, military and officials at 3; professionals and technologists at 2, so 29 slots per culture group. With ~500 states × ~3 culture groups that is about 45,000 slots, under today's 90,000 pops. Pops move from provinces to states; provinces keep geography only. Culture, language, religion and age band stay as Phase 0 attributes for later politics. Employment status and age structure are shares inside a pop (as in the spec), not extra slots.
*Alternative:* keep pops per province with the same grid: about 10× more slots (~260,000), with hash and save times growing to match.

**D2. Where static data lives.** The spec says goods, buildings, lines, generations and parameters come from data files compiled by `Sim.Scenario`.
*Recommendation:* new project `src/Sim.Scenario` (netstandard2.1, no packages). Data files are plain CSV tables in `data/`, parsed by a small hand-written reader, producing one read-only `StaticData` object (arrays) that `Sim.Core` reads. Static data isn't in `SimState`, but its hash is stored in saves and folded into the state hash, so a save or a multiplayer peer with different data is refused.

**D3. One store per system.** Phase 1 adds hundreds of arrays. Putting them all on `SimState`, plus one line each in `SimStateFields.Visit`, couples every system to one file.
*Recommendation:* each system's arrays live in its own store class (`EstablishmentStore`, `MarketStore`, `PopStore` and so on) with its own `Visit`. `SimState` holds the stores and calls their `Visit` in a fixed order. Hash, save and load keep working through `Visit`, and `EveryField_AffectsTheHash` still covers every array. This answers the "hand-registered fields" known limit for plug-and-play. The save becomes major version 2 (Phase 0 saves are refused, as the compatibility rule allows).

**D4. Systems from later phases.** The spec refers to the deal builder, relations, sway and spheres, technology research, situations and events, espionage, the warfare phase and migration.
*Recommendation:* each becomes a **hook**: a field or method with a fixed default (for example "relations are neutral", "no technology is researched beyond the start", "no deal is ever accepted"), tagged as a stopgap so the later phase replaces it. No behaviour is invented for them.

## Implementation notes (no decision needed)

- **Fixed-point maths.** The spec says `Math.BigMul`, which doesn't exist on netstandard2.1. The hand-written 128-bit maths (`UInt128Math`, SG-004) does the same job; nothing changes.
- **Gap rule precision.** The spec's raw formula `P × (10,000 + k × g ÷ 10,000) ÷ 10,000` truncates `k × g ÷ 10,000` to zero for housing (k = 0.25%) at gaps below 4%, though the spec says prices move above 1%. I compute `P × k × g` as one 128-bit product before dividing, which is the same formula without the early truncation.
- **Command slots.** The `Command` struct already holds the spec's fields (tick, slot, kind, two targets, two values). The slot is a `byte` (up to 255); with ~200 AI nations issuing commands that fits, but chartered corporations as slots later may not. Recorded as a known limit when it lands.
- **The debug command** (SG-006) is removed once the first real command (a policy lever, milestone 2) is in.
- **Synthetic load** (SG-005) is removed when real daily, weekly and monthly systems exist (end of milestone 3).

## Milestones

Each milestone lists its main new state (all named in the spec, so approved) and its exit check. "Test world" means the generated world from D1 and step 0.4.

### M0. Foundations

0.1 **Calendar.** Quarterly (`id % 90`) and yearly (`id % 360`) tiers in `SimTick.Run`, staggering by state id or corporation id; Bench, the determinism test and save tests move to 360-tick years. Tick order in CLAUDE.md updated.
0.2 **Maths helpers** in `Sim.Core`: fixed-point `Sqrt` (integer Newton), `Ln`, `Exp`, `Pow` (lookup tables with linear interpolation), with clamped inputs and tests against known values.
0.3 **Stores (D3)** and save v2.0, with the existing Phase 0 arrays moved into stores. No behaviour change: hashes before and after match.
0.4 **`Sim.Scenario` and static data (D2):** goods, building types, lines, generations, reference prices, batches, needs basket and the parameters in the spec's tables. Tests check the spec's counts (49 goods, 53 building types, 68 lines) and spot-check recipe values.
0.5 **Test world v2:** nations (the four majors plus AI nations), the 26 regions, states assigned to both, the pop slot grid (D1), and the `Slot` table (slot → nation).

*Exit:* determinism and budget green; static data loads and matches the spec's appendices; the test world has the D1 layout.

### M1. Production

1.1 Establishments (one per building type per state, about 14,000): capital by generation, line shares, automation `a_d` / `a_g`, output inventory, input inventory with policy days, owners (corporation ids are placeholders until M4).
1.2 Daily production against **fixed reference prices**: output = min(capacity, staff-limited, input-limited); upkeep, electricity and compute by automation (spec 5.3); generations and their multipliers.
1.3 Staffing: target staff and mix by automation; staffing is filled directly from the state's labour force until M3 (stopgap).

*Exit:* each line's output and input use matches Appendix B and C by hand calculation; daily production for 14,000 establishments costs under 5 ms a tick.

### M2. Markets and services

2.1 Market arrays (good × region; housing per state), daily clearing in index order, the gap rule, inventory cap and write-off.
2.2 Allocation regimes (market, state-guided, planned), rolling input contracts, made-to-order backlogs.
2.3 Commodity benchmarks and regional basis (transport term from test-data distances until M8), markup pricing with HHI.
2.4 Services layer: the 9 categories per state, capacity, demand, provision models, waiting share, quality and outcomes; electricity, compute and telecoms networks (telecoms prices wait on SPEC-014).
2.5 First real commands: policy levers for price caps, floors and subsidies, with command authority (SPEC-010) checked against the `Slot` table. SG-006 removed.

*Exit:* invariants hold (every unit produced is consumed, stored, written off or in transit; no price leaves 0.2–5× reference); a supply shock moves prices the way the gap rule says; clearing ~2,000 markets costs under 10 ms a tick.

### M3. Pops and labour

3.1 Pop spending in the spec's order (housing, debt service, needs, taxes and saving, budget shares), durables stocks, substitution, shortfalls and militancy and radicalism.
3.2 Labour: eligibility by education, matching, vacancies, layoffs (with hiring-week records), employment status shares, yearly wage rounds, monopsony, strikes, benefits and pay-as-you-go pensions. Replaces the M1 staffing stopgap.
3.3 Moving size between pop slots (retraining, natural mobility, education outcomes); births and deaths from needs and healthcare.
3.4 Remove the synthetic load (SG-005).

*Exit, the economic toy:* a 20-year run on the test world where unemployment rises when automation displaces workers and falls as they are re-employed or retrained, prices respond to demand, and money and goods invariants hold. (Tariff effects come in M8, when trade exists.)

### M4. Corporations and money

4.1 Corporations: the domestic sector corporation per industry per nation plus named test corporations; share registers by holder kind and nation; intangible capital; profit shifting.
4.2 Investment and funding (ROIC against WACC, new establishments, the funding order), capital under construction buying its spending mix, wear and refits; learning curves; sclerosis.
4.3 Banks and endogenous money, lending limits, government bonds, the equity index, sentiment, credit confidence, defaults, crunches and the banking crisis choice (a command).

*Exit:* money is conserved except for loans, repayments and central bank purchases; a confidence shock produces a credit crunch and recovery in a 20-year run.

### M5. Holders, housing and the credit cycle

5.1 Housing shares, the house price index, mortgages, securitisation.
5.2 Pension funds, asset managers, private credit and hedge funds, insurers and climate risk, sovereign wealth funds, ratings, commodity speculation.

*Exit:* the retirement-housing loop runs both ways in a scripted boom and bust; invariants hold.

### M6. The state

6.1 Taxes on real bases, spending programmes, debt dynamics, fiscal doctrines.
6.2 Administration capacity and burdens (placeholder coefficients until SPEC-013, stopgap), policies, stockpiles, the central bank (Taylor rule, QE), inflation expectations.

*Exit:* each fiscal doctrine behaves as the spec's table says in a 20-year run; automatic stabilisers appear without special rules.

### M7. Transition and resilience

Heat pumps and the EV share, the grid storage line and firming, stranded assets, gig and informal work, smuggling and black markets, inventory policy and disruption memory, Gini.

*Exit:* each piece's unit tests; the 20-year run still meets M3's and M6's checks.

### M8. Trade

8.1 Transport graph, route tables (Floyd–Warshall), chokepoint states, ports, freight fleets and rates, with the spec's test data (SPEC-012 holds the real data).
8.2 Flows: candidate suppliers, daily commodity and electricity arbitrage, monthly manufactured shares with home bias, term contracts.
8.3 Wedges: tariffs, quotas, standards, carbon charge, sanctions, export controls, finance and insurance; agreements and blocs; the rules-based order meter.
8.4 Balance of payments and the world lending pool; services trade; leverage; AI trade policy; sea-lane guarantors.

*Exit, Phase 1:* a 20-year run on the test world where prices, unemployment and growth respond sensibly to tariffs and automation, with every invariant holding, identical hashes across runs and processes, and the budget benchmark passing.

## Performance

The spec estimates ~1 ms a day for trade and lists clearing, staggered corporation decisions and staggered pop updates as the costs to watch. Each milestone measures with `tools/Bench` and states the cost of what it added. The 50 ms dev-machine ceiling and the 10-second yearly budget stand; if a milestone threatens them, it stops for a perf pass before going on.

## Not in this plan

The real 2037 Earth start state (separate work, SPEC-016), its trade data (SPEC-012), Unity, multiplayer networking, and every later-phase system behind the D4 hooks.
