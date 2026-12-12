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

The Phase 1 exit test: a 20-year solo run where prices, unemployment and growth respond sensibly to tariffs and automation. The design doc's Economy section sets the vision; these entries are the numbers and rules the code needs.

#### SPEC-001: the Phase 1 goods list

- **Blocks:** the goods data, markets, production, pop needs.
- **Question:** which exactly 20 goods are in Phase 1, and in which tier is each (raw, intermediate, advanced, consumer)?
- **An answer needs:** the list with a tier for each; which are strategic; which are needs, comforts or luxuries for pops.
- **Known:** the design doc's Goods table gives examples per tier and says 40–60 goods eventually. Energy and compute are networks, not goods.

#### SPEC-002: building types and recipes

- **Blocks:** production, employment, automation.
- **Question:** which building types exist in Phase 1, and what does each consume and produce?
- **An answer needs:** for each building: inputs and outputs per unit of output, staffing mix by pop type (of the nine), and its base automation level and which automation path (physical or cognitive) applies.
- **Known:** buildings live in states, employ pops and have an automation level from 0 to 100% (Production and ownership, Automation).

#### SPEC-003: pop needs and consumption

- **Blocks:** demand, pop budgets, unrest from unmet needs.
- **Question:** what does a pop buy, and how much?
- **An answer needs:** the goods in each tier (needs, comforts, luxuries); quantity per person per period; how income is split across the tiers and savings; how unmet needs raise militancy.
- **Known:** Core loop step 3 (pop budgets); the cost-of-living index (Pop types).

#### SPEC-004: the price rule

- **Blocks:** markets.
- **Question:** how does a market price move each day?
- **An answer needs:** the rule linking price change to the supply/demand gap (for example: price moves by k% of the gap per day), any floor and ceiling relative to a base price, and each good's base price.
- **Known:** prices update daily (Tick schedule); shortages raise prices and gluts bankrupt firms (Core loop step 4).

#### SPEC-005: wages, hiring and job eligibility

- **Blocks:** the labour market, unemployment.
- **Question:** how are wages set, and who can take which job?
- **An answer needs:** how wages respond to labour supply and demand per skill tier; which pop types and education levels can fill each building's job slots; the hiring and firing order; what unemployed pops receive.
- **Known:** Core loop step 7 (labour market); unemployed pops keep their type (Pop types).

#### SPEC-006: investment and growth

- **Blocks:** growth, which the Phase 1 exit test requires.
- **Question:** who builds new buildings, and when?
- **An answer needs:** where investment money comes from in Phase 1 (pop savings, state budget); how an owner picks what to build (expected return?); build time and cost; when buildings close.
- **Known:** Core loop steps 2 and 5 (firms, investment pool). Interest rates and foreign capital may wait for Phase 3.

#### SPEC-007: firms and ownership granularity

- **Blocks:** the production data layout. This one matters most for memory and speed.
- **Question:** what is a "firm" in the data: one per building, one per industry per state, or something else? Which ownership kinds exist in Phase 1?
- **An answer needs:** the unit that holds a cash balance and makes decisions, and roughly how many of them exist on the full map.
- **Known:** the design doc lists four ownership kinds (state, domestic capitalists, multinational, co-op). Scale guide: one per building type per state is about 500 states × 20 types = 10,000 entities.

#### SPEC-008: money units and scale

- **Blocks:** every monetary value.
- **Question:** what does one unit of money mean in the sim (one dollar, one thousand, one million)?
- **An answer needs:** the unit, and whether Phase 1 has one world currency or one per nation.
- **Known:** values are fixed-point with 4 decimal places and a maximum of about 9.2 × 10^14 units. World GDP in 2037 is likely on the order of 1.5–2 × 10^14 USD (nominal), so whole dollars leave little headroom for sums; millions of dollars leave plenty, but make small per-pop amounts coarse. Currencies are Phase 3 in the roadmap.

#### SPEC-009: market regions and trade routes

- **Blocks:** markets, trade.
- **Question:** which market regions exist in Phase 1, which states belong to each, and which trade routes connect them?
- **An answer needs:** the region list for the four majors and the rest of the world; each route's endpoints, capacity, cost and risk; how tariffs apply on a route.
- **Known:** 15–25 market regions on Earth; flow goes from low to high price until the gap is below transport cost plus tariffs (Markets and trade).

### Commands

#### SPEC-010: command authority

- **Blocks:** validation of real (non-debug) commands, from Phase 1 on.
- **Question:** who may issue which command? How do player slots map to nations, and can a player act on another nation's states?
- **An answer needs:** the slot-to-nation mapping, and the rule each command kind checks (for example: you may set tariffs only for your own nation).
- **Known:** commands carry the issuing player's slot. Phase 0 has only a debug command, which skips this check.

## Resolved

None yet.
