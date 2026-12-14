# Phase 1 plan: the Earth economy

**Status: approved by the user 2026-12-13; M0 started.** D1 is option A.

The rules come from `docs/phase1-economy-spec.md` (the spec) and `docs/spec-009-trade.md`. The milestones follow the spec's build order (section 19). Each milestone is several small PRs (one per numbered step), each with its tests, each keeping the determinism test and the budget benchmark green. Decided already: everything runs on the generated test world (SPEC-016), the sim year is 360 ticks (SPEC-015), and fields the spec defines are approved (CLAUDE.md).

## Decisions this plan needs

These are layout and structure choices the spec leaves to implementation. D1 was decided by the user. The others have a recommendation, and approving the plan approves it unless you say otherwise.

**D1. Pop layout.** Two documents pull in different directions. `design.md` (Population and culture) says a pop is a group in a **province** sharing a type, culture, language, religion and age band, about 30 per province and 90,000 in all, and migration and assimilation work province by province. The spec gives each pop one `State`, one occupation and one education level, with people moving between occupations and education levels (retraining, mobility, education outcomes). Phase 0 has a fixed pop count, contiguous by province. Moving people between pops means either a fixed grid of slots (people move size, and their per-head deposits and debts, between existing pops) or pops created and removed at run time.

- **Option A (recommended): province pops, one per occupation, education as shares.** A pop is (province, identity group, occupation), where the identity group is culture, language and religion, as in `design.md`. Every identity group in a province has all 9 occupation pops (size can be zero), so a change of occupation moves size between existing pops. Education becomes 4 shares inside the pop rather than one value; eligibility, retraining and the quality index read the shares. Age structure uses the spec's working and retired shares instead of an age-band attribute. About 3,000 provinces × 3 identity groups × 9 occupations = 81,000 pops, close to today. *Costs:* a pop's wealth is shared across its education levels, and the spec's "median for the pop's occupation and education" comparison uses occupation only. `design.md`'s age band becomes shares.
- **Option B: province pops, fully split, created as needed.** A pop is (province, identity group, age band, occupation, education). Each province reserves spare pop slots; a move into a new combination takes the lowest free slot, and empty pops are freed. Faithful to both documents, but it adds free-slot management, a fallback when a province runs out of slots, and more pops to hash and save.
- **Option C: state pops in a fixed grid.** Follow the spec literally: a pop is (state, culture group, occupation, education), 29 valid combinations, about 45,000 pops. The simplest and cheapest, but pops lose their province, which `design.md` needs for migration, assimilation, cost of living and the map.

**Chosen 2026-12-13: option A**, to keep `design.md`'s province pops and identities (realism) at today's pop count (performance). B was considered and dropped: splitting by age band and education would give 300,000–750,000 pops (3–8× the hash, save and memory cost) and need a merge rule, while the spec's rules set wages, savings and spending by occupation only, so the extra split stores differences no rule reads.

Any of these reverses the Phase 0 "fixed pop count, contiguous by province" decision in part, and changes the benchmark world.

**D2. Where static data lives.** The spec says goods, buildings, lines, generations and parameters come from data files compiled by `Sim.Scenario`.
*Recommendation:* new project `src/Sim.Scenario` (netstandard2.1, no packages). Data files are plain CSV tables in `data/`, parsed by a small hand-written reader that turns decimals straight into `Fixed` (never through `double`). The `StaticData` type (read-only arrays) is defined in `Sim.Core`; `Sim.Scenario` references `Sim.Core` and fills it, so the sim never depends on the compiler. The banned-API analyzer and the IL-scan determinism guard extend to `Sim.Scenario`. Static data isn't in `SimState`, but its hash is stored in saves and folded into the state hash, so a save or a multiplayer peer with different data is refused.

**D3. One store per system.** Phase 1 adds hundreds of arrays. Putting them all on `SimState`, plus one line each in `SimStateFields.Visit`, couples every system to one file.
*Recommendation:* each system's arrays live in its own store class (`EstablishmentStore`, `MarketStore`, `PopStore` and so on) with its own `Visit`. `SimState` holds the stores and calls their `Visit` in a fixed order. Hash, save and load keep working through `Visit`, and `EveryField_AffectsTheHash` still covers every array. This answers the "hand-registered fields" known limit for plug-and-play. The save becomes major version 2 (Phase 0 saves are refused, as the compatibility rule allows).

**D4. Systems from later phases.** The spec refers to the deal builder, relations, sway and spheres, technology research, situations and events, espionage, the warfare phase and migration.
*Recommendation:* each becomes a **hook**: a field or method with a fixed default (for example "relations are neutral", "no technology is researched beyond the start", "no deal is ever accepted"), tagged as a stopgap so the later phase replaces it. No behaviour is invented for them.

**D5. Where the money goes before M4 and M6.** In the spec, sales revenue belongs to corporations (M4) and taxes and benefits to the state budget (M6), but production, wages and pop spending come earlier. Without somewhere for the money to go, M1–M3 can't test that money is conserved.
*Recommendation:* bring two spec-defined pieces forward. In M1, the **domestic sector corporation** per industry per nation, with `Cash`, owns every establishment and receives its revenue and pays its costs and wages; it pays out 50% of profit (the spec's default payout) to its nation's capitalist pops. In M3, each nation gets a **budget balance** that collects income and payroll tax at the spec's starting rates and pays unemployment benefits and pay-as-you-go pensions. Pop deposits are plain cash until banks arrive in M4. Then money circulates among pops, corporations and states from M3 on, and the conservation test means something. The rest of the budget arrives in M6.

## Implementation notes (no decision needed)

- **360-tick year.** The spec's daily figures (2,740 money units a level a day; the needs basket per day) are annual ÷ 365. They are used as written, and rates quoted per year are divided by 360. So one sim year produces 360 days of output, about 1.4% less than the annual figure the daily rate came from. The mismatch moves somewhere; it doesn't disappear. Tuning absorbs it.
- **AI nations' commands.** The spec has AI nations issue commands through the same path as players, but the sim keeps no command queue (the caller owns the log). Where AI decisions run is open as SPEC-017, which blocks only M8.4 (AI trade policy). Rules the spec writes as automatic (the Taylor rule, fiscal doctrines, corporation decisions) are sim rules, not commands, so they aren't blocked.

- **Fixed-point maths.** The spec says `Math.BigMul`, which doesn't exist on netstandard2.1. The hand-written 128-bit maths (`UInt128Math`, SG-004) does the same job; nothing changes.
- **Gap rule precision.** The spec's raw formula `P × (10,000 + k × g ÷ 10,000) ÷ 10,000` truncates `k × g ÷ 10,000` to zero for housing (k = 0.25%) at gaps below 4%, though the spec says prices move above 1%. I compute `P × k × g` as one 128-bit product before dividing, which is the same formula without the early truncation.
- **Command slots.** The `Command` struct already holds the spec's fields (tick, slot, kind, two targets, two values). The slot is a `byte` (up to 255); with ~200 AI nations issuing commands that fits, but chartered corporations as slots later may not. Recorded as a known limit when it lands.
- **The debug command** (SG-006) is removed once the first real command (a policy lever, milestone 2) is in.
- **Synthetic load** (SG-005) is removed when real daily, weekly and monthly systems exist (end of milestone 3).

## Milestones

Each milestone lists its main new state (all named in the spec, so approved) and its exit check. "Test world" means the generated world from step 0.5.

### M0. Foundations

0.1 **Calendar.** Quarterly (`id % 90`) and yearly (`id % 360`) tiers in `SimTick.Run`, staggering by state id or corporation id; Bench, the determinism test and save tests move to 360-tick years. Tick order in CLAUDE.md updated.
0.2 **Maths helpers** in `Sim.Core`: fixed-point `Sqrt` (integer Newton), `Ln`, `Exp`, `Pow` (lookup tables with linear interpolation), with clamped inputs and tests against known values.
0.3 **Stores (D3)**, with the existing Phase 0 arrays moved into stores. No behaviour change: hashes before and after match. *Done 2026-12-13:* the visit order is unchanged, so the save bytes are identical and the save stays v1.0.
0.4 **`Sim.Scenario` and static data (D2):** goods, building types, lines, generations, reference prices, batches, needs basket and the parameters in the spec's tables. Tests check the spec's counts (49 goods, 53 building types, 68 lines) and spot-check recipe values. *Done 2026-12-13:* products (goods, networks and services in one table), buildings, lines, inputs, generations with modifiers, learning groups and the needs basket. Parameters for later systems (capital classes, wages, finance) are added with the milestone that uses them, so each system brings its own data. The static data hash exists; it goes into saves when the state first depends on the data (M1).
0.5 **Test world v2:** nations (the four majors plus AI nations), the 26 regions, states assigned to both, the pop layout from D1, and the `Slot` table (slot → nation). *Done 2026-12-13:* nations 0–3 are the majors (in `Major` order), each owning states only in its SPEC-009 regions; other nations share the 15 remaining regions. Each province holds 2–4 identity groups of 9 occupation pops (80,919 pops at the default seed, about 9 billion people, about 75% native). Education is 4 shares per pop; working and retired shares per pop. 4 slots, one per major, slot 0 human. Save format 2.0 (six entity counts in the header); raw save 6.9 MB, 1.0 MB gzip. The static data hash joins the save in M1, when establishments first depend on the data.

*Exit:* determinism and budget green; static data loads and matches the spec's appendices; the test world has the D1 layout.

### M1. Production

1.1 Establishments (one per building type per state, about 14,000): capital by generation, line shares, automation `a_d` / `a_g`, output inventory, input inventory with policy days, owners. The domestic sector corporations with `Cash` (D5) own them all until M4 adds the rest. *Done 2026-12-13:* establishments are dense, one row per state per building type (26,871 on the test world, most idle), so investment can open an industry anywhere; capital is held per state per line and per generation slot (line shares follow from it), since a power plant's lines need different κ; κ, build months and wear per capital class are in `data/capital_classes.csv`; one domestic sector corporation per building type per nation (2,650); a_d from the 2037 base (minor nations copy a major, SG-009), a_g = 0; save format 3.0 carries the static data hash. Staffing (1.2) now comes before production (1.3), since production reads staff.
1.2 Staffing: target staff and mix by automation; staffing is filled directly from the state's labour force until M3 (stopgap). *Done 2026-12-13:* weekly `Staffing` job; generation recipes are resolved once at load (`GenerationRecipeTable`); hiring is SG-010. **Calibrate before M3:** the test world's establishments want about 1.2 billion workers against a 4.4 billion labour force (the real 2037 world employs about 3.5 billion, informal work included), so M3's labour market would show mass unemployment until the test world's capacity, or the start state (SPEC-016), is sized to its population.
1.3 Daily production against **fixed reference prices**, with revenue, input costs and wages posted to the owner's cash (D5): output = min(capacity, staff-limited, input-limited); upkeep, electricity and compute by automation (spec 5.3); generations and their multipliers. *Done 2026-12-13:* daily `Production` job; utilisation is the scarcest occupation's staff ÷ target; inputs scale with output (including a_g's extra output); upkeep is paid on installed capacity; wages per state and occupation (`States.Wage`, test values from spec 8.4's relativities). Inputs are never short until M2 (SG-011), so the input-limited term arrives with markets. D5's 50% profit payout to capitalist pops moves to M3, with pop deposits. Save format 4.0 (staff and wage fields). On the test world 8% of active corporations lose money (mostly labour-heavy sectors in low-wage, low-automation nations) and world profit is about $53tn a year on $180tn of output: part of the calibration before M3.

*Exit:* each line's output and input use matches Appendix B and C by hand calculation; daily production for 14,000 establishments costs under 5 ms a tick. *Met 2026-12-13:* `ProductionTests` checks farm flows at a_d 0 and 1, a_g 0.5, half staffing, a legacy generation, data centres, cognitive compute, and one base level of all 68 lines; Bench: 1.41 ms a day for 14,656 active establishments.

### M2. Markets and services

2.1 Market arrays (good × region; housing per state), daily clearing in index order, the gap rule, inventory cap and write-off.

*Decided 2026-12-13 (user):* the test world gets a **stand-in final buyer** per market (a stopgap until pops, investment, state procurement and trade arrive in M3, M4, M6 and M8) and is **sized from demand**. Measured before: each good was made at about $1.8tn a year regardless of need; machinery was used at 6.5× its production, chemicals, components, gas, coal and business services were short, and five region × good cells had use but no producer. *Step 2.1a, done:* `TestWorldGenerator` grows producers until every region makes at least what its own establishments use of each good and network (+5% headroom; 99% in 2.1a, raised to 100% in 2.1b because a market starting even slightly short has no stand-in to give way and climbs to 5×), at the utilisation staffing reaches, growing only producers that are at least 95% staffed and adding one where a region has none. Best effort: a region short of the right workers stays short (seed 2037 balances fully; seed 99 leaves grain in one region at 56%, farmers being scarce there).
*Step 2.1b, done 2026-12-13:* `Systems.Markets` (daily, after `Production`) clears 1,755 markets on the test world: goods per region (`MarketStore`, dense region × product so networks slot in at 2.4) and housing per state. Production now draws recipe inputs, upkeep and robots from input stock, so output is input-limited (the scarcest recipe input; upkeep shortfalls don't stop output, their wear comes with M4), and puts goods and housing output into output stock (30 days of capacity, excess written off; housing can't be stored). Choices the spec leaves open, all tunable: input stock aims at 10 days of use (the spec's just-in-time end, until corporations set it); buyers order a day's use plus a tenth of the gap to target, and sellers offer today's output plus a tenth of carried stock, so a stock isn't dumped on a market that balances day to day (9.4 counts inventory in supply). One fill ratio per market, shared cumulatively in index order with an exact 128-bit share-out (`Fixed.MulDiv`), so units sold equal units bought. Markup goods use the gap rule until 2.3. The stand-in buyer is SG-012; `DemandByClass[5]` waits on SPEC-018 (the spec doesn't name the classes; it blocks 2.2, not 2.1). Networks and services stay at reference price (SG-011, narrowed) until 2.4. Per-tick buffers live in `SimState.Scratch`, outside the hash and save. Save format 5.0. Bench: markets 1.83 ms a day, production 3.1 ms (was 1.45: a needs pass before running), 1.96 s a year (was 0.82). Unshocked (seed 2037, 10 years): no market reaches a price bound, 7 of 1,755 move 4–13%, no establishment is input-limited, and input stocks hold at 10 days. A first version balanced regions to 99% of use; the 14 cells left just short had no stand-in to give way (only the stand-in's demand bends to price, and nothing invests yet), climbed to 5× within 2 years and by year 3 made 546 establishments input-limited. So 2.1b balances to 100%, and a region whose producers can't hire gets a new producer in its state with the most spare labour (up to 3 times; seed 123456789 still leaves two farm-good cells at 91% and 98%). The stock days and offer rate are SG-013; markup goods priced by the gap rule are SG-014.
2.2 Allocation regimes (market, state-guided, planned), rolling input contracts, made-to-order backlogs.
2.3 Commodity benchmarks and regional basis (transport term from test-data distances until M8), markup pricing with HHI.
*Step 2.3a, done 2026-12-13:* benchmark goods (raw goods, fuels, metals, bulk chemicals; `pricing = benchmark` in `products.csv`) have one world price per good (`Markets.WorldPrice`), moved daily by the gap rule on world supply and demand, and a basis per regional market (`Markets.Basis`) moved by the shortage term, 5% of the world price a day at full regional gap, within ±50%; region price = world + basis, clamped to 0.2–5× reference. The speculative position (spec 10.9) waits for its writer in M5. No transport or tariff term until M8 (SG-015): every region on the test world produces what it uses of every benchmark good (checked on seeds 2037, 99 and 123456789), so the cheapest supplier is local, and test-data distances would be route data M8 replaces. Save format 6.0. Measured over 10 unshocked years: seeds 2037 and 99 unchanged in kind (no price at a bound, no establishment input-limited, input stocks at 10 days; 61 and 89 bases non-zero, one at ±50%). Seed 123456789's two short cells now stop at 3.0× (livestock) and 2.7× (grain) instead of 5×, with the same 48 input-limited establishments; the short region lifts the world livestock price to 2× because no other region can sell to it (SG-015).
*Step 2.3b, done 2026-12-14:* markup pricing (spec 9.3). A monthly corporation-keyed job (`Systems.Pricing`, the first in the corporation tier, staggered by corporation id) sets each corporation's asking price per markup good and region: P* = c (1 + μ) with μ = μ_sector (new `markup` column in `products.csv`; intermediates 10%, decided 2026-12-14) + 0.1 (u − 0.85) ÷ 0.15 − 0.1 (inventory days − 30) ÷ 30, moved toward by at most 2% a month within 0.2–5× reference. c is today's daily cost of the corporation's lines in the region (inputs at regional prices, wages shared by output value, WACC × capital) ÷ daily output. Asks are held per line row (`Establishments.Price`, the spec's `PriceByGoodRegion`; a known limit for M4's multiple owners). A markup market's price is its sellers' offer-weighted average ask: buyers and the stand-in pay it, each seller receives its own ask; the gap rule no longer applies to them (SG-014 removed). Placeholders: WACC 8% (SG-016); HHI adds nothing while every corporation is a domestic sector one (SPEC-019, user-approved until M4), intangibles 0, the π^e branch and the lose-buyers rule wait (SG-017). The test world starts at the markup equilibrium (30 uncapped rounds; a further round moves no ask): starting at reference instead, prices would settle at 0.49–2.51× and the stand-in, which spends a fixed amount, would leave about 260 of 676 markup markets more than 5% short. The stand-in's base is scaled so it takes the same quantity at the starting price. Save format 7.0. Over 10 unshocked years, seed 2037: no price at a bound, no establishment input-limited; one cell (region 19 staple food) follows cheaper grain down to 0.76× its start and runs 24% short, because nothing but the stand-in responds to price until M3 and M4. Seed 123456789: food made from its short grain and livestock passes the cost on (about 1.75×), and input-limited establishments stay at 48.
2.4 Services layer: the 9 categories per state, capacity, demand, provision models, waiting share, quality and outcomes; electricity, compute and telecoms networks (telecoms prices wait on SPEC-014).
2.5 First real commands: policy levers for price caps, floors and subsidies, with command authority (SPEC-010) checked against the `Slot` table. SG-006 removed.

*Exit:* invariants hold (every unit produced is consumed, stored, written off or in transit; no price leaves 0.2–5× reference); a supply shock moves prices the way the gap rule says; clearing ~2,000 markets costs under 10 ms a tick.

### M3. Pops and labour

3.1 Pop spending in the spec's order (housing, debt service, needs, taxes and saving, budget shares), durables stocks, substitution, shortfalls and militancy and radicalism.
3.2 Labour: eligibility by education, matching, vacancies, layoffs (with hiring-week records), employment status shares, yearly wage rounds, monopsony, strikes. Replaces the M1 staffing stopgap.
3.3 The nation budget balance (D5): income and payroll tax, unemployment benefits, pay-as-you-go pensions.
3.4 Moving people between pops (D1) (retraining, natural mobility, education outcomes); births and deaths from needs and healthcare.
3.5 Remove the synthetic load (SG-005).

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
