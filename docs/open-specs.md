# Open specs

Design specifics that implementation needs and `docs/design.md` doesn't yet pin down. Each entry **blocks** the work it names: that work waits until the entry is answered in the design doc. The specifics are decided in the design sessions, not invented during implementation.

**Rules**

- An entry gets the next free id (`SPEC-###`); ids are never reused.
- Each entry is self-contained, so it can be pasted into a design session: the question, why it blocks, what an answer must include, and what's already known.
- A "Starting point" is optional context (real-world anchors, constraints from the code). It is not a decision.
- When the design doc answers an entry, move it to "Resolved" with the date and the design doc section that holds the answer, then unblock the work.
- During implementation, a missing specific becomes a new entry here, and the work that needs it stops. It is never filled in with a guess.

## Open

### Phase 1: the economic toy

The Phase 1 rules are settled in `docs/phase1-economy-spec.md` and `docs/spec-009-trade.md` (2026-12-13; see Resolved). These entries are what those documents leave open, or what came up when they were checked against the code.

SPEC-012, 013, 017 and 018 were resolved on 2026-12-14 (see Resolved).

#### SPEC-019: does a domestic sector corporation count as one seller in market concentration?

- **Blocks:** nothing now. Until M4 the user chose (2026-12-14) to treat a domestic sector corporation as many small firms, adding nothing to HHI (SG-017). The design session's answer is still wanted before named corporations (M4) and the antitrust levers (spec 6) that read HHI.
- **Question:** when HHI is computed from sellers' shares of a region's market for a good, how does a domestic sector corporation count?
- **An answer needs:** the rule (one seller; many small firms adding nothing; or a fixed number of equal firms, with the number), and whether it changes once named corporations arrive (M4).
- **Known:**
  - Until M4 every nation has one domestic sector corporation per industry (spec 6: it "owns everything else", so it stands in for the nation's smaller firms).
  - Counted literally as one seller, a major nation alone in its regions is a monopolist in every industry (HHI = 1). Across markets the output-weighted HHI averages 0.66, which adds about 33 points of markup.
  - Measured on seed 2037 by iterating P* = c(1 + μ) to a fixed point, with a placeholder 8% WACC and utilisation and inventory terms left out: manufactured prices settle at 0.93–2.34× reference (about 1.5× on average) with the HHI term, and 0.69–1.69× (about 1.1×) without it. Neither runs to the 5× bound.
- **Starting point:** treating it as many small firms (adding nothing to HHI) keeps concentration a property of named corporations, which is where the antitrust levers act.


#### SPEC-020: service quality's references

- **Blocks:** nothing now (nothing reads quality until M3). Needed before M3, whose healthcare death-rate and education outcomes multiply by Q × served share, and so inherit any bias in Q's baseline.
- **Question:** spec 4.2's Q = 0.5 × (staff per user ÷ reference) + 0.3 × staff education index + 0.2 × compute support index, with Q = 1 the 2037 OECD average. What are the reference staff per user, the education index's scale, and the compute support index's scale?
- **An answer needs:** the reference staff per user per category (or how it's derived, e.g. from the recipe's staff per lot at 2037 OECD automation); the education index as a formula over staff education shares, normalised to 1 at the OECD average; and whether the compute index is compute support ÷ its 10% maximum or something else.
- **Known:** implemented as stopgaps (SG-021): the staff term is capacity ÷ demand (capped at 1.5), education index 1, compute index the providers' output-weighted automation. On the test world quality sits at 0.80–0.90, not 1, because the compute index is near 0 at 2037 automation. If the OECD average is meant to be 1, either the terms are normalised to their 2037 values or the weights apply to deviations from them.
- **Starting point:** normalising each term to its 2037 OECD value (so each is 1 at the average) keeps Q = 1 as the spec's baseline and lets outcomes read deviations.

#### SPEC-021: the services stand-in buyer as a saved field

- **Blocks:** nothing (raised for the record, under the `SimState` field rule). `Services.StandInBase` is a saved field the spec's `ServiceMarket` doesn't name.
- **Question:** is the services layer's stand-in buyer covered by the stand-in decision of 2026-12-13 (SG-012, "a stand-in final buyer per market"), as the goods markets' `Markets.StandInBase` is?
- **An answer needs:** yes (it goes when M3 and M6 bring pops' and the state's service demand), or another way to size demand until then.
- **Known:** without it, the 7 categories no firm buys (everything but business services, and finance only once loans exist) have no demand at all, so their prices would fall to 0.2× reference and their providers would earn nothing. It's sized at start to take what firms leave of each pool's capacity, like the goods stand-in.

#### SPEC-022: how a price floor pays sellers and moves the price

- **Blocks:** price floors (step 2.5c). Caps, subsidies and command authority go ahead without it.
- **Decided already (user, 2026-12-14):** a floor is support buying. After clearing, the nation buys its own sellers' unsold output at the floor into a national stockpile (spec 9.6's stock per good, with its 0.1% a month storage cost). Domestic buyers still pay the market price. Paid from nowhere until state budgets (M6), with the cost recorded.
- **Question:** two rules the decision leaves open. (1) While the regional price is below the floor, are the nation's sellers also topped up to the floor on what they sell in the market, or paid the market price for those sales and the floor only for what the state buys? (2) Does the state's support buying count as demand in the price rule (SPEC-018's state class), so it lifts the regional price, or does it happen after the price is set and leave it alone?
- **An answer needs:** a yes or no to each, and, if support buying moves the price, whether it counts on the day it happens or the next day.
- **Known:**
  - Without a top-up, a seller is paid less for units it sells than for units it fails to sell, so the rule rewards not selling.
  - If support buying doesn't count as demand, the regional price never rises toward the floor: the state keeps buying the same surplus every day.
  - In a region shared with other nations, either way the floor nation's purchases also lift (or don't lift) the price its neighbours pay.
  - Only storable goods can have a floor: networks and housing can't be stockpiled.
- **Starting point:** top up market sales to the floor (EU intervention buying sets a price no seller accepts less than), and count support buying as state demand on the same day, so the gap rule moves the price toward the floor.

#### SPEC-023: what a price cap covers

- **Blocks:** price caps (step 2.5b). Also needs SPEC-024.
- **Decided already (user, 2026-12-14):** a cap is a domestic sub-market. While the regional price is above a nation's cap, the nation's own sellers in the region serve its buyers first at the cap; foreign sellers stop selling to it (imports stop); any domestic surplus is sold to the rest of the region at the market price; a shortage is rationed by the nation's allocation regime.
- **Question:** (1) Which markets can be capped: goods only, or electricity, compute and telecoms too (real energy price caps, such as Britain's 2022 one, are on electricity)? Housing has its own lever (rent control, spec 10.x). (2) The spec's black market under a binding cap (spec 17: up to 25% of supply sold off-book at the uncapped price, blunted by admin capacity): now, or when admin capacity arrives (SPEC-013's coverage)? (3) Contracted inputs under a cap: are contract prices above the cap cut to the cap, or do contracts keep their price?
- **An answer needs:** the list of capped market kinds, when black markets start, and the contract rule.
- **Known:**
  - Networks are shared out inside Production (`Markets.AllocateNetworks`), before goods clear, so capping them adds the sub-market there as well.
  - The black market's 25% is a *guess* in the spec and is meant to scale with admin capacity, which has no system yet.
- **Starting point:** goods only in 2.5 (networks once the goods version has been tested); black markets with admin capacity (a stopgap until then); contracts above the cap are paid at the cap.

#### SPEC-024: the stand-in buyer's nation

- **Blocks:** price caps (2.5b), and consumer subsidies for pops (the pops buyer class) in 2.5a. Subsidies for firms go ahead.
- **Question:** the stand-in final buyer (SG-012) is one buyer per regional market, counted as pops, with no nation. A cap's domestic sub-market and a nation's subsidy for pops both need the nation's own pops' demand. Until M3 brings real pops' demand, how is the stand-in shared between the nations in a region?
- **An answer needs:** the rule (for example, by the nations' shares of the region's population, or of its income once M3 has it) and whether the shares are fixed at start or follow population.
- **Known:**
  - Pops already know their state, so population per nation per region can be counted at any time; no new saved field is needed.
  - The goods stand-in demands base × reference ÷ price, so a nation's share paying a capped or subsidised price would take more.
  - The services stand-in is already per state (`Services.StandInBase`), so it has a nation.
- **Starting point:** by population share, recounted when used (it's replaced in M3 anyway).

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

### Resolved 2026-12-14

From the design session's response of 2026-12-14; these answers are the full record (the section numbers refer to the consolidated spec's numbering, but that text was not written out separately, so `docs/phase1-economy-spec.md` is unchanged). Numbers marked *estimate* are first guesses kept in data, to tune in playtests.

| Entry | Answer |
| --- | --- |
| SPEC-012: trade scenario data | Stopgap dataset approved (consolidated spec 11.1), anchored to EIA chokepoint flows (Hormuz ~20.9 Mb/d, Malacca ~23.2, Suez+SUMED ~4.9, Bab el-Mandeb ~4.2, Cape ~9.1), the Saudi East–West bypass (~7 Mb/d), Drewry WCI container rates, IGU LNG capacity and UNCTAD fleet size; war-risk premiums from observed 2026 Gulf ranges. Build the graph, freight market and solver against it; compiling real datasets later is a data task, not a blocker |
| SPEC-013: administration numbers | Consolidated spec 5.6 (+ 13.1). The admin point (AP) = one official with 2037 US-level tools. Capacity = officials employed in government offices × productivity, productivity = staff(a_ref 39%) ÷ staff(a_d) × (1 + a_g) × (1 + 2D); government office levels cap officials. Burdens: core 2 AP per 1,000 people; local 500 per state; tax per taxpayer (formal 0.5, self-employed 3, gig 2 per 1,000), 2,000 per tax enacted, 5 per $1bn collected; per-case rates for pensions, benefits, UBI, public services, state-owned establishments, customs, sanctions, export controls, price controls, subsidies, stockpiles, retraining and directed credit (full table in 5.6). Sclerosis multiplies the total by (1 + 0.5s). Check: US ~1.7M AP, ~210 government office levels. Coverage c: tax efficiency 1 − 0.5(1 − c); state-owned productivity −0.2(1 − c); policies apply at share c, newest fail first; no bonus above 1. Start state: officials from real public-administration employment |
| SPEC-017: where AI nations decide | Consolidated spec 18. Inside the tick on every client, after human commands and before the economy step, through the same Validate/Apply path with no queue or delay; pending effects are state. Slot id = nation id; corporation slots = nation count + corporation id; debug slot −1 in dev builds only. An autopilot flag per domain lets humans hand parts of their nation to the AI. Budget about 2 ms a tick |
| SPEC-018: the five buyer classes | Consolidated spec 9.8. Classes in order: 0 contract, 1 firm spot (with priority and other sub-totals), 2 pops, 3 state, 4 export. Stockpile purchases run after clearing. In a shortage, contracts fill first; the rest splits pro rata between nations plus an export bucket; inside each nation the allocation regime's order applies (9.7) |

Approved with the same round (no new blockers): bureaucratic friction F = clamp(0.5s + 0.3·max(0, 1 − c) + 0.2k) × (1 − 0.6D), which drags build times (now through F rather than sclerosis directly), adds compliance service purchases, policy lag, lower welfare take-up and gig/self-employed tax compliance, and leakage of state spending (5.10, 5.9); digital government D, a reform programme (≤ +0.05 a year, half rate while officials resist) raising admin productivity, cutting friction and informality, displacing officials and raising surveillance capability (5.10, 5.6); ideology condition signals stored monthly per nation for the politics phase (5.10); business-services input to goods lines scaling with income per head, up to 1.5× at $80k, tested against real service employment shares (5.1, 19); and the Nation fields GovOfficials, AdminCapacity, AdminBurden, AdminCoverage, Friction, DigitalGov, Corruption, DigitalReformSpend, ConditionSignals (3). Still open, not blocking: SPEC-012's real dataset, and the admin, friction and digital-government coefficients and start values (*estimates*).

Assumed in the spec and not blocking: militancy and radicalism run 0–100; ageing raising healthcare demand is open. The new service buildings' recipes, service outcome coefficients, provision shares and sclerosis rates are first guesses to tune in playtests.
