# Design criteria

Approved by the user 2026-12-15. Written from the design pillars in `docs/design.md` and `CLAUDE.md`.

Open specs (`docs/open-specs.md`) can be settled in Claude Code sessions as well as in separate design sessions. In a Claude Code session, Claude proposes and the user decides: nothing is built from a proposal until the user approves it, and the approved answer is written into the spec or design doc like any other resolution.

## What a proposal contains

1. **The question**, restated in one or two sentences, with what it blocks.
2. **Two or three options.** At least one is the most realistic option even if it is costly to build. When Claude would rather not build the option it judges best, it says so.
3. **Each option scored against the criteria below**: a short line per criterion, not a number.
4. **Build cost, kept separate from merit**: new saved fields, systems touched, bookkeeping, risk to the tick budget. Claude is also the implementer, so it states this cost apart from the option's merits, so that ease of building doesn't pass itself off as good design.
5. **A recommendation**, and what would change it.
6. **How it will be checked**: the test or measurement that shows the design does what it claims once built.

## Player agency and material conditions

Decided with the user, 2026-12-15. Player agency comes first among the pillars, and materialism says outcomes emerge from conditions. They are reconciled by one rule: **conditions set the price of a choice, never whether it exists.** People make their own history, but not under circumstances of their own choosing.

1. **Agency decides whether a choice exists; materialism decides its cost and consequences.** Nothing is forbidden for being historically or ideologically unlikely (supranationalism in a nationalist age, intervention buying in a market economy, automation against the unions). It costs political capital, legitimacy and bloc resistance, and the sim pushes back with reactions, unrest and capital flight.
2. **Hard limits only for accounting and physics.** Money and goods are conserved; reach, logistics, admin capacity and technology bound what can be done. Ideology and politics impose costs, not walls.
3. **The deepest agency is changing the conditions.** In the short run the player is bound by inertia (blocs, institutions, stocks); in the long run investment, education, digital government, treaties and institutional reform reshape the conditions that constrain them.
4. **The forces are visible.** Before choosing, the player can see which classes back or oppose a policy, what pressure is building and what a choice is likely to cost.
5. **AI follows conditions; players may defy them.** AI nations take their defaults from their conditions (weighted by chance, rule 7); humans may go against the grain under the same rules and costs, so multiplayer stays fair.
6. **When the two conflict, keep the choice and let conditions price it.** Never remove the choice.
7. **Conditions weight the dice; chance rolls them (user, 2026-12-15).** No two games may end the same way. Small random events can have wide effects, so AI nations don't act as a deterministic function of their conditions, and history stays contingent:
   - **AI choices are weighted, not fixed.** Conditions set the odds of each option; the AI draws from them, and its leaders carry temperaments (risk appetite, ideological lean) drawn when they take office.
   - **Small contingent events** (a harvest, an accident, a leader's death, a discovery, a scandal) happen with odds that conditions set, and the sim's feedbacks amplify them: a shock that lands in a fragile nation spreads, the same shock in a stable one fades.
   - **Path dependence.** Early outcomes lock in through institutions, stocks and identities, so divergences grow rather than average out.
   - **Determinism is kept.** Every draw comes from the sim's one seeded RNG, in a fixed order, so lockstep and replays still match; each new game gets a new seed, and the same seed and commands replay the same history.
   - **Within plausibility.** Chance never breaks accounting or physics, and a run's variation stays inside what the conditions make plausible.

## Criteria

In priority order, matching the pillars in `docs/design.md`. When they conflict, the proposal says which one wins and why.

1. **Player agency.** It gives a real choice, the player can see its effect within a reasonable time, and the effect rewards or punishes the choice. Hidden effects only count if the UI can expose them later.
2. **Verisimilitude.** The outcome is plausible, and the sim itself prevents absurd results.
   - It has a real-world anchor (a historical case, a measured number or a standard economic result), with a source where one exists. Numbers without a source are marked *estimate* and kept in data.
   - It doesn't produce artefacts a player could exploit or that look broken (oscillation, cliff edges, free money).
3. **Materialism.** Effects come from the economic state, not from scripts. Political and social outcomes are read from material conditions.
4. **Multiplayer first.** Deterministic, decided inside the tick from state and commands, and fair between human and AI nations. It gives players something to negotiate over, not something to grind alone.
5. **Performance.** Its cost against the tick budget and the yearly benchmark is estimated, and measured once built. Prefer designs that stay inert (cost nothing) when not in use.
6. **Minimal state and bookkeeping.** Prefer rules computed from existing state over new saved fields. Every new `SimState` field still needs the user's approval.
7. **Moddability.** Numbers live in data files where a modder would want them (see the moddability scope: data and art, no scripting).
8. **Self-contained.** It fits one system or a clear seam between two, and can be added or removed without rewiring others. Any coupling it creates is named.

## Scope

- **Settled here:** specifics raised during implementation (numbers, formulas, rules for edge cases), like SPEC-025 and SPEC-026.
- **Better in a design session, unless the user says otherwise:** new systems or phases (politics, war, space), where the research and the whole-game picture matter more than the code.
