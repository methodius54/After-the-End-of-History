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

#### SPEC-014: telecoms network numbers

- **Blocks:** telecoms prices and the telecoms operator's revenue.
- **Question:** what are a telecom unit's reference price, price batch and daily price rate?
- **An answer needs:** the three values, as Appendices A and D give them for electricity and compute.
- **Known:** section 4.2 defines the telecoms operator (2,740 telecom units per level per day) and the draw of digital services (0.05 units per lot), but Appendices A and D have no telecoms row.

#### SPEC-015: the sim calendar

- **Blocks:** quarterly and yearly jobs, and every rate quoted "per year" or "per month".
- **Question:** how many ticks make a month, a quarter and a year, and how are quarterly, yearly and per-corporation jobs staggered?
- **An answer needs:** ticks per month, quarter and year; the stagger rule for each cadence and for jobs keyed by corporation id rather than state id.
- **Known:** the code runs 365 ticks a year (Bench, determinism test) while "monthly" means `stateId % 30 == tick % 30`, so a monthly job runs about 12.17 times a year. Section 2.5 of the spec says "day `i mod 30` of the month", and calendar dates are for display only (CLAUDE.md). Real months have 28 to 31 days.

#### SPEC-016: Phase 1 scope, exit test and start-state geography

- **Blocks:** the Phase 1 plan.
- **Question:** what does Phase 1 include, how is it judged finished, and which map does it run on?
- **An answer needs:** (1) whether the consolidated spec replaces the `design.md` roadmap entry for Phase 1, which says 20 goods and a Unity map with 3 map modes; (2) the exit test, or a checkpoint per build step if the whole spec is one phase; (3) whether systems are built against the generated test world (given nations, 26 regions and states) with the real 2037 Earth start state as a separate later piece of work.
- **Known:** the spec has 49 goods, 53 buildings, finance, trade blocs and sea-lane guarantors, and no Unity work. Its start state (section 12) needs real state-level data (population, deposits, capital by building, ownership) that doesn't exist yet. It also refers to systems from later phases (the deal builder, relations, sway, situations, technology), which need stubs or hooks.

### Commands

None open.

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

Assumed in the spec and not blocking: militancy and radicalism run 0–100; ageing raising healthcare demand is open. The new service buildings' recipes, service outcome coefficients, provision shares and sclerosis rates are first guesses to tune in playtests.
