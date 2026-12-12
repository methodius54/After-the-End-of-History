---
name: add-command
description: Use when adding a player or AI action that changes sim state (e.g. set tariff, sign treaty, build factory). Covers the command payload, validation, apply logic, serialisation and tests.
---

# Add a command

Commands are the only way to change sim state from outside (architecture rule 5). They are what lockstep multiplayer sends, so every machine must accept or reject each one identically.

1. **Design.** Read the action's section in `docs/design.md`: who can issue it, what it targets, what it changes. Ask the user if it's unclear. Done when every field and every rejection rule traces to the design doc or an answer from the user.
2. **Type id.** Add the command kind to the command type enum in `src/Sim.Core/Commands/` with an explicit numeric value. Append only: existing values are never renumbered or reused, so old command logs and saves stay readable.
3. **Payload.** Define its fields as plain integers and `Fixed` values: issuing nation id, target ids, amounts. Commands use a fixed-size layout with no references, strings or floats, so the queue is allocation-free.
4. **Validate.** Write a pure function that takes the state and the command and returns a reason code (`Ok` or why it's rejected). It checks every index is in range and every value is legal, including that applying it can't overflow `Fixed`. Rejection is a normal outcome; validation never throws.
5. **Apply.** Runs at its scheduled tick, before the daily systems (see "Tick order" in `CLAUDE.md`), in the fixed order: tick, then player slot, then sequence number. It writes only `SimState` arrays.
6. **Serialise.** Add it to the command log format (the hand-written versioned binary format, the same approach as saves). Done when a round-trip test passes.
7. **Player feedback.** Note what the player needs to see when it succeeds or is rejected (the player agency pillar). List UI needs as follow-ups; build UI only if asked.
8. **Tests:**
   - validation rejects each kind of bad input (out-of-range ids, illegal values, overflow);
   - apply changes exactly the expected arrays;
   - a replayed log containing the command gives the same hash, and a log without it gives a different one.

   Then run the `determinism-check` skill.
