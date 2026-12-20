# Open specs

Design specifics that implementation needs and `docs/design.md` doesn't yet pin down. Each entry **blocks** the work it names: that work waits until the entry is answered in the design doc. The specifics are decided by the user, in design sessions or on a proposal made in a Claude Code session, not invented during implementation.

**Rules**

- An entry gets the next free id (`SPEC-###`); ids are never reused.
- Each entry is self-contained, so it can be pasted into a design session: the question, why it blocks, what an answer must include, and what's already known.
- A "Starting point" is optional context (real-world anchors, constraints from the code). It is not a decision.
- When the design doc answers an entry, move it to "Resolved" with the date and the design doc section that holds the answer, then unblock the work.
- During implementation, a missing specific becomes a new entry here, and the work that needs it stops. It is never filled in with a guess: Claude may propose an answer (`docs/design-criteria.md`), but the work stays stopped until the user approves it.

## Open

### Phase 1: the economic toy

The Phase 1 rules are settled in `docs/phase1-economy-spec.md` and `docs/spec-009-trade.md` (2026-12-13; see Resolved). These entries are what those documents leave open, or what came up when they were checked against the code.

SPEC-012, 013, 017 and 018 were resolved on 2026-12-14, and SPEC-019 to 024 in a second round the same day (see Resolved). SPEC-025 to SPEC-027 resolved 2026-12-15 (see Resolved). SPEC-028 to SPEC-032 resolved 2026-12-16 and SPEC-034 and SPEC-035 on 2026-12-17 (see Resolved). Open: SPEC-033, SPEC-036, SPEC-037.

### SPEC-033: demographic transition in the real start state

- **Question:** how birth and death rates move with a nation's development in the real world (SPEC-016), so that young, poor nations age and slow their growth as incomes, education, urbanisation and healthcare rise (`design.md`, Population and culture), instead of keeping fixed rates.
- **Why it blocks:** nothing yet. The test world uses SPEC-029's fixed rates, a stopgap the user accepted 2026-12-16 on the condition that the real world gets a demographic transition. It blocks the real start state's demography.
- **An answer must include:** what drives the birth rate (income, education, urbanisation, religion, healthcare quality) and how strongly; the death rate's base by age share and its link to the healthcare outcome (spec 4.2) and shortfalls (7.5); how the working and retired shares move; per-nation 2037 starting values and where they come from.
- **Starting point:** UN World Population Prospects (crude birth and death rates, age structure, projections to 2100) as calibration targets; the spec already has modifiers from unmet needs (7.5) and healthcare (4.2).

### SPEC-037: deferring durables replacement

*Raised 2026-12-20 in step 3.3b; a proposal for the user to decide.*

- **Question:** spec 7.3: "when credit confidence < 0.4 or the pop's real income fell over the last year, replacement is cut by up to 50% (linear in the shortfall)". What is "the shortfall" for each trigger, and what shortfall gives the full 50% cut? And what remembers last year's real income?
- **Why it blocks:** deferral only (step 3.3b built the stocks and purchases without it, SG-031). Without deferral, durables follow income one for one at the replacement margin, so a recession doesn't show its classic deep drop in car sales.
- **What's known:** credit confidence arrives with banks (M4), so until then only the income trigger can work. Real income needs a consumer price index per nation (step 3.5). The spec's Pop shape names no "income a year ago" field; it does name `ConsumptionAboveNeedsLastYear`, which 3.5 keeps for radicalism (7.5).
- **Options:**
  - **A. Real income, new field (recommended).** A per-pop `RealIncomeLastYear` (income ÷ CPI, set yearly). Shortfall s = 1 − real income now ÷ a year ago. Cut = 50% × min(1, s ÷ 10%): the full cut at a 10% fall, a deep household recession (*estimate*; US light-vehicle sales fell about 35% from 2007 to 2009 while real disposable income per head fell only a few percent: approximate figures, to be sourced in `docs/research.md` before approval). Confidence (M4): cut = 50% × (0.4 − c) ÷ 0.4 below 0.4; the larger cut applies. The cut applies to the replacement term (stock ÷ life), not the gap term. Built with 3.5.
    - *Verisimilitude:* durables swing harder than income, as they do. *Agency:* stimulus that props up income props up car makers. *Performance:* one compare per pop a month. *State:* one new per-pop field.
  - **B. Real consumption above needs (no new field).** Use `ConsumptionAboveNeedsLastYear` instead of income. No new field, but it is circular: deferral cuts consumption, which deepens next year's deferral.
  - **C. Leave deferral out until M4**, with both triggers together.
- **Recommendation:** A, built in step 3.5 with the CPI. What would change it: if the user wants no new pop field, B with the durables purchases left out of the comparison.

### SPEC-036: labour turnover and re-entry to the labour force

*Raised 2026-12-18 by M3 lane B (step 3.4a); a proposal for the user to decide.*

- **Question:** spec 8.2–8.3 move people out of jobs only by layoffs (loss-making, unpaid wages, inventory over cap; step 3.4b), and out of the labour force after 12 months unemployed (2% a month). Nothing brings the not-seeking back, and in a steady economy nobody quits or is let go. Step 3.4a's 10-year run (seed 2037, no shocks) shows the result: no hires at rest, spells growing without limit, and the long-term unemployed draining out of the labour force. Unemployment falls from 7.9% to 1.5% and participation from 76.9% to 71.8% of working age, a one-way drift with no real-world counterpart (a real economy at rest keeps a roughly stable natural rate through churn).
- **Why it blocks:** nothing is built on it yet. Step 3.4a follows the spec as written. It matters for M3's exit check (unemployment rising after an automation shock, then partly recovering) and for the benefit and politics rules that read spell length.
- **Options:**
  - **A. Turnover and re-entry (realistic).** Each month a separation rate s of the employed leave their jobs (quits, ends of contracts, small-firm closures the sim doesn't model), becoming unemployed and opening vacancies at their establishments, so matching runs every month at rest. Not-seeking people of working age re-enter at a rate rising with the state's vacancies ÷ unemployed. Anchors: US JOLTS total separations about 3.5–4% of employment a month (layoffs about 1%, quits about 2.3%); euro-area flows are about half the US's (*estimate*: 2% a month). Re-entry: US flows from not-in-labour-force to the labour force are about 3–4% a month of the not-in-labour-force who say they want a job (BLS gross flows).
    - *Agency:* job-search services and labour-market policy (later levers) act on real flows.
    - *Verisimilitude:* a stable natural rate, spells that settle, recoveries after shocks.
    - *Materialism:* participation follows labour demand.
    - *Performance:* about the cost of matching, already monthly (estimate under +0.1 ms a day).
    - *State:* no new field; s and the re-entry rate go in data per nation.
  - **B. Re-entry only.** Keep no turnover, but let not-seeking people return when a state has vacancies.
    - Fixes the drift, but at rest there are no hires, so spells still grow and benefits run out for everyone.
    - Cheaper. Less realistic: no churn and no frictional unemployment.
  - **C. Spec as written.** Accept the one-way drift until a later milestone.
- **Recommendation:** A, with s = 3% a month for the US, 2% for Europe, 2.5% for China and Russia (*estimates*, in data), and re-entry at 3% a month × min(1, V ÷ U) of the working-age not-seeking. What would change it: if the per-state flows prove costly, s could apply per state and occupation rather than per pop.
- **Check:** a 20-year unshocked run holds unemployment within ±1 point of its year-1 value and participation within ±2 points; after a 10% automation shock in one sector, unemployment in that state rises, then falls back at least halfway within 2 years.

## Resolved

All resolved on 2026-12-13 in the design sessions. Where the two documents differ, `docs/phase1-economy-spec.md` wins. It names older per-spec files (`spec-002-buildings.md` and others) and `resolutions-log.md` that hold the reasoning; those aren't in the repo.

| Entry | Answer |
| --- | --- |
| SPEC-001: goods list | `phase1-economy-spec.md` section 4.1 (49 goods, tiers, strategic list); services moved to the services layer, section 4.2 |
| SPEC-002: buildings and recipes | Sections 5.1–5.4 and Appendices B and C (53 building types, 68 lines) |
| SPEC-003: pop needs and consumption | Section 7 and Appendix E |
| SPEC-004: price rule | Section 9 and Appendices A and D |
| SPEC-005: wages, hiring, eligibility | Section 8 |
| SPEC-006: investment and growth | Section 10 |
| SPEC-007: firms and ownership | Section 6 (establishments, one per building type per state, ~14,000; corporations, 1,500–3,000) |
| SPEC-008: money units | Section 2.1 (1 unit = $1,000, one world currency) |
| SPEC-009: market regions and trade | Rules: `docs/spec-009-trade.md`, summarised in section 11. Scenario data is still open as SPEC-012 |
| SPEC-010: command authority | Section 18 |
| SPEC-011: state finances and the energy transition | Sections 13–17. The id was used in the design sessions (`spec-011-state-and-transition.md`) and never had an entry here |
| SPEC-014: telecoms network numbers | Resolved 2026-12-13 from the spec's own definitions, following its intent: a level is 2,740 money units of output a day at reference price and the telecoms operator makes 2,740 units, so a telecom unit's reference price is 1.00; the batch rule (at least 10 money units) gives 10. The daily price rate is 2%, as for compute (a guess, tune in playtests). In `data/products.csv` |
| SPEC-015: the sim calendar | Decided by the user 2026-12-13: a sim month is 30 ticks, a quarter 90, a year 360. Jobs stagger by `id % 30 == tick % 30` (monthly), `id % 90 == tick % 90` (quarterly) and `id % 360 == tick % 360` (yearly), where `id` is the state id or, for corporation jobs, the corporation id. The displayed calendar maps ticks to dates |
| SPEC-016: Phase 1 scope, exit test and map | Decided by the user 2026-12-13: the consolidated spec defines Phase 1 (it replaces the `design.md` roadmap entry; no Unity work in Phase 1), built in the spec's section 19 order as milestones, each with its own exit check. Systems are built and tested on the generated test world, extended with nations, the 26 regions and establishments; the real 2037 Earth start state is separate work |

### Resolved 2026-12-17

| Spec | Answer |
| --- | --- |
| SPEC-035: spending that responds to relative prices | User approved 2026-12-17 (option B), raised by the user the same day. Producers keep fixed recipes: energy and every other input per unit of output change only with technology (generations, automation; M4 investment), so a price rise passes into the product's cost, not into its recipe. Households: each 7.2 category's share above needs is scaled by its relative price, share_c ∝ base_c × (1 + (1 − ε_c)(P_c − 1)), clamped to 0.5–2 × base and renormalised to sum to 1 (so a dear necessity squeezes the other categories); P_c is the category's cost at today's local prices ÷ at reference, weighted by its product splits. Within a category the splits shift the same way with a substitution elasticity. *Estimates* in `budget_categories.csv`: ε food 0.5, clothing 0.9, housing 0.6, energy 0.3, durables 1.2, healthcare 0.5, education 0.6, leisure 1.3, other services 1.0; substitution 0.5 between electricity and fuel, 1.0 elsewhere (anchors: Labandeira et al. 2017 energy −0.2 short run, −0.6 long run; Andreyeva et al. 2010 food −0.3 to −0.8). At reference prices the shares are 7.2's table. Built in step 3.3. Check: shares sum to 1; doubling energy prices raises its money share and cuts its quantity by about 15–20%; doubling fuel alone raises electricity's split |
| SPEC-034: products inside spec 7.2's budget categories | User approved 2026-12-17 for the test world, noting that the real split between electricity and fuel (and the other services) should be fluid, responding to market conditions (spec 7.6's substitution is the start). `data/budget_products.csv`: energy 42% electricity, 58% refined fuel (the needs basket's $50 to $70); other services 50% business, 25% finance, 20% software and digital, 5% telecoms (OECD use per head: 7.2, 3.6, 3.0 and 0.65 lots); food is processed food; durables by spec 7.3 (cars 50%, electronics 25%, household goods 25%). Two implementation choices that serve 7.2's wording, flagged with it: shares are interpolated linearly between band anchors of $5k, $20k, $55k and $110k a head (the bands' middles, and $110k for the open top band), flat beyond the ends; and a goods category's 35% retail margin comes out of its own spending, so spending above needs adds up to income |

### Resolved 2026-12-16

| Spec | Answer |
| --- | --- |
| SPEC-029: births, deaths and ageing in the test world | User accepted 2026-12-16 as a stopgap for the test world only; the real world needs a demographic transition (SPEC-033). Each pop's size is children + working + retired (shares). Yearly per state, staggered: births 1.6% of size, into children; deaths 0.8% of size, taken mostly from the retired share; 1/18 of children become working, 1/45 of working retire (*test values*). Spec 7.5's needs modifiers (death up to +50%, births up to −20%) and 4.2's healthcare factor apply on top. A stopgap tag at the code site |
| SPEC-030: personal income tax below the top rate | User approved 2026-12-16. Marginal rates by section 7.2's income bands per head: under $10k 0%; $10–30k 0.4 × the top rate; $30–80k 0.7 × top; over $80k the top rate (13.1's starts: US 40%, EU 45%, China 45%, Russia 15%). Compliance by employment status as in 13.1 |
| SPEC-031: labour data the spec leaves out | User approved 2026-12-16. Majors (*test values*): union density US 10%, EU 23%, China 5%, Russia 25%; minimum wage as a share of the skilled wage US 0.3, EU 0.5, China 0.4, Russia 0.4; national saving modifier (points added to 7.2's rates) US −3, EU 0, China +10, Russia 0; severance weeks US 0, EU 20 (spec 8.3), China 20, Russia 9. Benefits, pensions and status shares for the majors are spec 8.2 and 8.5's. Other nations copy China's or Russia's figures alternately by nation id, as SG-009 does for automation (a stopgap until SPEC-016) |
| SPEC-032: new `SimState` fields for M3 | User approved 2026-12-16. `Pops.RecentHires` (people hired in the last 13 weeks, so layoffs fall on the last hired, spec 8.3); `Pops.Underemployed` (people working below their occupation, 7.5 and 8.1); a per-state household purse (`States.HouseholdDemand` per state and product, money a day; `States.HouseholdCash`) with each pop's monthly contribution (`Pops.Contribution`), so monthly budgets are paid daily without a per-pop daily loop; a consumer price index per nation (`Nations.PriceIndex`, for real income in 7.3 and 7.5 and π₁₂ in 9.5). Pops and establishments need no link: labour markets are per state and occupation, and the sum of pops' employment equals establishments' staff (a load check) |
| SPEC-028: the numbers behind SPEC-020's quality references | User approved option A, 2026-12-16 (spec 4.2). a_ref per category = the mean of the US's and Europe's 2037 base automation for its building (`lines.csv`, already in data; an OECD proxy). OECD-average use per head = `quality_ref_use` on the service rows of `products.csv`, lots a year (sourced 2026-12-16/17 from OECD Health at a Glance 2025, Education at a Glance 2025, OECD value added by activity 2022 (Table 6A) and World Bank GDP per head, projected to 2037 at 1.5% a year real; derivation in `docs/data-sources/README.md`: retail and logistics 9.2, business services 7.2, finance 3.6, software and digital 3.0, healthcare 4.8, education 3.1, leisure 2.2, construction 2.9, administration 4.2). S = providers' staff ÷ the people in the pool's area; S_ref = staff per level at a_ref × use per head ÷ output per level; C ÷ C_ref = the pool's automation ÷ a_ref. Options considered: B (references computed at start from the world's averages, a new saved field and no fixed anchor) and C (keep SG-021's terms). |

### Resolved 2026-12-15

Decided with the user in a Claude Code session, the first spec settled there rather than in a separate design session.

| Entry | Answer |
| --- | --- |
| SPEC-027: does a floor lift the price when markets clear? | Spec 9.6. A floor has a mode, chosen by the nation. **Deficiency payment** (as built in 2.5c, the US farm-bill model): top-ups to the floor plus buying the unsold; on markets that clear it barely moves the price (measured: grain, steel, processed food unchanged over 90 days). **Intervention buying** (EU before 1992, China's minimum purchase prices, India's MSP): below the floor, sellers sell to the state at the floor instead of the market: all of their offer at 5% or more below the floor (*estimate*), falling linearly to none at the floor, the mirror of SPEC-026; no top-up on market sales. Benchmark goods only (markup goods' prices come from costs, so the state would buy their output for ever). The national model only sets limits: a planned economy may only intervene. AI nations (later) pick the mode from conditions: poor supply reliability or food-security worry → intervention and stockpiles; fiscal room and competitive producers → deficiency payments. Measured (seed 2037, floor 1.3× day-1 price): steel settles at 0.995× the floor; grain overshoots to 1.21× and stays (measured 2026-12-15: intervention takes the region's whole offer for the first four days, the region stays short afterwards, fill 0.66 rising to 0.89 by day 150, and the basis climbs to its +½ world price clamp while the world price barely moves, 30.1 to 31.5; nothing pulls it back until releases, SG-024, and a supply response, M4) |
| SPEC-026: a cap that switches itself off | Spec 9.6. Imports fade instead of stopping at once: while the market price is within 5% above a binding cap (*estimate*), the capped nation asks the rest of the region for a share s of its shortfall, s = 1 at the cap falling linearly to 0 at 1.05 × cap. Import demand competes as spot demand; what is granted is served at the cap, its money joins the regional pool (the region's sellers share the discount). The band sits above the cap, not below: below the cap it has no legal effect. No new saved field. Measured (seed 2037, cap 0.8 × day-1 price, 120 days, every nation sharing a region): grain and refined-fuel caps switched up to 93 times before, at most 2 after, with prices settling 0–4% above the cap |
| SPEC-025: producer subsidy and the asking price | Spec 9.3. Partial pass-through: P* = c (1 + μ) ÷ (1 + θ r), θ = 1 − 0.5 HHI (full pass-through in a competitive market, half for a monopolist facing linear demand). No new field: `Pricing` already has the HHI term. Until SPEC-019's step gives HHI real values (SG-017), θ = 1 |

### Resolved 2026-12-14, second round

From the design session's second response of 2026-12-14, which also replaced `docs/phase1-economy-spec.md` with the consolidated spec (new: 1.1 modding, 1.2 eras, the admin fields in 3, 4.2's quality and stand-in notes, 5.6, 5.10, 6, 9.6's floors, caps and stand-in split, 9.8, 11.1, 18). Numbers marked *estimate* are first guesses kept in data.

| Entry | Answer |
| --- | --- |
| SPEC-019: domestic sector corporation in HHI | Spec 6. It counts as N equal firms: adds share² ÷ N to the HHI, N a per-industry `EquivalentFirmCount` in data (*estimates*: chips, aircraft, chip tools 3–4; shipbuilding, defence, nuclear fuel, telecoms 5–6; vehicles, refining, pharma, mining, oil and gas 8–15; steel, chemicals, machinery, electronics 15–25; services 30; food, textiles, consumer goods 50–60; farms, construction, housing, hospitality 200). Replaces SG-017's "adds nothing" now; from M4 named corporations count at their real shares and only the domestic corporation's leftover share uses N |
| SPEC-020: service quality references | Spec 4.2. Q = clamp(0, 1.5, 0.5 × min(1.5, S/S_ref) + 0.3 × E/E_ref + 0.2 × min(2, C/C_ref)), each term normalised to its 2037 OECD-average value per category: S_ref = the recipe's staff per lot at OECD-average 2037 automation × OECD-average use per head; E = staff education index (tertiary 1.0, secondary 0.6, basic 0.3), E_ref the OECD-average staffing's index; C_ref = the OECD-average 2037 compute share for the category. Replaces SG-021's quality stopgap |
| SPEC-021: services stand-in as a saved field | Spec 4.2 and `ServiceMarket` (3). Yes, covered by SG-012: `Services.StandInBase` is a temporary saved field; pops' part goes in M3, the state's in M6 |
| SPEC-022: price floors | Spec 9.6. (1) Top-up: while the regional price is below the floor, the nation's sellers are paid the floor on all their sales; the state pays the difference (recorded). (2) Support buying counts as state-class demand (9.8 class 3) on the same day, so the gap rule lifts the regional price toward the floor (and neighbours' prices in a shared region). Storable goods only; support stocks carry the stockpile admin burden |
| SPEC-023: price caps | Spec 9.6. (1) Goods now (2.5b); electricity once the goods version passes its tests, inside `Markets.AllocateNetworks`; no compute or telecoms caps in Phase 1; housing uses rent control. (2) No black market until admin coverage and friction are coded (a stopgap); then off-book share = min(0.25, 0.5 × (P_uncapped ÷ cap − 1)) × (1 − 0.5 × min(c, 1)) × (1 + F), sold at the uncapped price, untaxed. (3) Contracts priced above the cap are paid at the cap; the seller may end the contract at its next renewal without penalty |
| SPEC-024: the stand-in buyer's nation | Spec 9.6. The goods stand-in is split between a region's nations by population share, recounted when used, no new saved field. Each slice demands base × reference ÷ the price it faces. Replaced in M3 |

### Resolved 2026-12-14

From the design session's response of 2026-12-14; these answers are the full record (the section numbers refer to the consolidated spec's numbering, written into `docs/phase1-economy-spec.md` with the second round). Numbers marked *estimate* are first guesses kept in data, to tune in playtests.

| Entry | Answer |
| --- | --- |
| SPEC-012: trade scenario data | Stopgap dataset approved (consolidated spec 11.1), anchored to EIA chokepoint flows (Hormuz ~20.9 Mb/d, Malacca ~23.2, Suez+SUMED ~4.9, Bab el-Mandeb ~4.2, Cape ~9.1), the Saudi East–West bypass (~7 Mb/d), Drewry WCI container rates, IGU LNG capacity and UNCTAD fleet size; war-risk premiums from observed 2026 Gulf ranges. Build the graph, freight market and solver against it; compiling real datasets later is a data task, not a blocker |
| SPEC-013: administration numbers | Consolidated spec 5.6 (+ 13.1). The admin point (AP) = one official with 2037 US-level tools. Capacity = officials employed in government offices × productivity, productivity = staff(a_ref 39%) ÷ staff(a_d) × (1 + a_g) × (1 + 2D); government office levels cap officials. Burdens: core 2 AP per 1,000 people; local 500 per state; tax per taxpayer (formal 0.5, self-employed 3, gig 2 per 1,000), 2,000 per tax enacted, 5 per $1bn collected; per-case rates for pensions, benefits, UBI, public services, state-owned establishments, customs, sanctions, export controls, price controls, subsidies, stockpiles, retraining and directed credit (full table in 5.6). Sclerosis multiplies the total by (1 + 0.5s). Check: US ~1.7M AP, ~210 government office levels. Coverage c: tax efficiency 1 − 0.5(1 − c); state-owned productivity −0.2(1 − c); policies apply at share c, newest fail first; no bonus above 1. Start state: officials from real public-administration employment |
| SPEC-017: where AI nations decide | Consolidated spec 18. Inside the tick on every client, after human commands and before the economy step, through the same Validate/Apply path with no queue or delay; pending effects are state. Slot id = nation id; corporation slots = nation count + corporation id; debug slot −1 in dev builds only. An autopilot flag per domain lets humans hand parts of their nation to the AI. Budget about 2 ms a tick |
| SPEC-018: the five buyer classes | Consolidated spec 9.8. Classes in order: 0 contract, 1 firm spot (with priority and other sub-totals), 2 pops, 3 state, 4 export. Stockpile purchases run after clearing. In a shortage, contracts fill first; the rest splits pro rata between nations plus an export bucket; inside each nation the allocation regime's order applies (9.7) |

Approved with the same round (no new blockers): bureaucratic friction F = clamp(0.5s + 0.3·max(0, 1 − c) + 0.2k) × (1 − 0.6D), which drags build times (now through F rather than sclerosis directly), adds compliance service purchases, policy lag, lower welfare take-up and gig/self-employed tax compliance, and leakage of state spending (5.10, 5.9); digital government D, a reform programme (≤ +0.05 a year, half rate while officials resist) raising admin productivity, cutting friction and informality, displacing officials and raising surveillance capability (5.10, 5.6); ideology condition signals stored monthly per nation for the politics phase (5.10); business-services input to goods lines scaling with income per head, up to 1.5× at $80k, tested against real service employment shares (5.1, 19); and the Nation fields GovOfficials, AdminCapacity, AdminBurden, AdminCoverage, Friction, DigitalGov, Corruption, DigitalReformSpend, ConditionSignals (3). Still open, not blocking: SPEC-012's real dataset, and the admin, friction and digital-government coefficients and start values (*estimates*).

Assumed in the spec and not blocking: militancy and radicalism run 0–100; ageing raising healthcare demand is open. The new service buildings' recipes, service outcome coefficients, provision shares and sclerosis rates are first guesses to tune in playtests.
