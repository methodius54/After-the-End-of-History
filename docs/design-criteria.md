# Design criteria

**DRAFT (2026-12-15), written by Claude from the design pillars in `CLAUDE.md` for the user to edit. Not in force until the user approves it.**

Open specs (`docs/open-specs.md`) can be settled in Claude Code sessions as well as in separate design sessions. In a Claude Code session, Claude proposes and the user decides: nothing is built from a proposal until the user approves it, and the approved answer is written into the spec or design doc like any other resolution.

## What a proposal contains

1. **The question**, restated in one or two sentences, with what it blocks.
2. **Two or three options.** At least one is the most realistic option even if it is costly to build. When Claude would rather not build the option it judges best, it says so.
3. **Each option scored against the criteria below**: a short line per criterion, not a number.
4. **Build cost, kept separate from merit**: new saved fields, systems touched, bookkeeping, risk to the tick budget. Claude is also the implementer, so it states this cost apart from the option's merits, so that ease of building doesn't pass itself off as good design.
5. **A recommendation**, and what would change it.
6. **How it will be checked**: the test or measurement that shows the design does what it claims once built.

## Criteria

Roughly in priority order. When they conflict, the proposal says which one wins and why.

1. **Verisimilitude.** The outcome is plausible, and the sim itself prevents absurd results.
   - It has a real-world anchor (a historical case, a measured number or a standard economic result), with a source where one exists. Numbers without a source are marked *estimate* and kept in data.
   - It doesn't produce artefacts a player could exploit or that look broken (oscillation, cliff edges, free money).
2. **Player agency.** It gives a real choice, the player can see its effect within a reasonable time, and the effect rewards or punishes the choice. Hidden effects only count if the UI can expose them later.
3. **Materialism.** Effects come from the economic state, not from scripts. Political and social outcomes are read from material conditions.
4. **Multiplayer first.** Deterministic, decided inside the tick from state and commands, and fair between human and AI nations. It gives players something to negotiate over, not something to grind alone.
5. **Performance.** Its cost against the tick budget and the yearly benchmark is estimated, and measured once built. Prefer designs that stay inert (cost nothing) when not in use.
6. **Minimal state and bookkeeping.** Prefer rules computed from existing state over new saved fields. Every new `SimState` field still needs the user's approval.
7. **Moddability.** Numbers live in data files where a modder would want them (see the moddability scope: data and art, no scripting).
8. **Self-contained.** It fits one system or a clear seam between two, and can be added or removed without rewiring others. Any coupling it creates is named.

## Scope

- **Settled here:** specifics raised during implementation (numbers, formulas, rules for edge cases), like SPEC-025 and SPEC-026.
- **Better in a design session, unless the user says otherwise:** new systems or phases (politics, war, space), where the research and the whole-game picture matter more than the code.
