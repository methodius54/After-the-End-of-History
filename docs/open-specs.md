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

#### SPEC-012: trade scenario data

- **Blocks:** the final 2037 start state for trade. Not the trade code: that is built and tested against test data from `spec-009-trade.md`.
- **Question:** what are the real figures for the transport graph and the starting flows?
- **An answer needs:** edge lengths in km (sea lanes and land corridors), port capacities per terminal kind, electricity interconnector capacities, the gravity seed for 2037 flows, and the approximate anchor figures checked against sources (chokepoint shares, freight rates, insurance premiums, pipeline capacities).
- **Known:** `phase1-economy-spec.md` section 21 and `spec-009-trade.md` section 21 list these as pending.

#### SPEC-013: administration numbers

- **Blocks:** final values for admin capacity and burdens. The accounting is built with placeholder coefficients in data, each recorded as a stopgap.
- **Question:** how much admin capacity does a level of government office give, and what does each burden cost?
- **An answer needs:** capacity per government office level; cost per burden (tax collection, state-owned firms, welfare, tariffs and trade policy, retraining, state-directed credit).
- **Known:** `phase1-economy-spec.md` sections 5.6 and 21.

#### SPEC-018: the five buyer classes of a market

- **Blocks:** M2.2 (allocation regimes: the order in which buyer groups are served when a market is short) and M2.5's consumer subsidies "per buyer class". Not M2.1: markets clear with one fill ratio for all buyers, and store total demand.
- **Question:** what are the five classes in the spec's `Market.DemandByClass[5]`?
- **An answer needs:** the five classes, and how each buyer maps to one: establishments (contract and spot), pops, the state (procurement, public provision, stockpiles), export buyers, and any other.
- **Known:** the data shape names `DemandByClass[5]` (spec section 3) and the clearing rule collects "demand by class" (9.4), but no section lists the classes. Section 9.7 orders buyer groups differently by regime: contract buyers, spot buyers, a priority list of strategic sectors (defence, state-owned establishments, energy, chips), and export buyers; 9.6 adds stockpile buys after all other buyers and consumer subsidies per buyer class. A plausible reading is establishments, pops, state, exports and stockpiles, with contract versus spot as a separate split inside establishments, but that is a guess.

### Commands

#### SPEC-017: where AI nations decide

- **Blocks:** M8.4 (AI trade policy and player autopilot) in `docs/phase1-plan.md`, and any later AI that issues commands.
- **Question:** where do AI nations' decisions run, and how do they reach the sim as commands?
- **An answer needs:** whether AI runs inside the tick (deterministically, producing commands for a later tick) or outside it (each client or the host runs it and sends commands into the log); the delay between an AI decision and its command applying; how AI slots are numbered beside player slots.
- **Known:** the spec says AI nations issue commands through the same path and checks as players (section 18). The sim keeps no command queue: the caller owns the log (CLAUDE.md, Phase 0 decisions). Rules the spec writes as automatic (Taylor rule, fiscal doctrines, corporation decisions) are sim rules, not commands, and aren't blocked.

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

Assumed in the spec and not blocking: militancy and radicalism run 0–100; ageing raising healthcare demand is open. The new service buildings' recipes, service outcome coefficients, provision shares and sclerosis rates are first guesses to tune in playtests.
