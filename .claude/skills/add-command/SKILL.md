---
name: add-command
description: Use when adding a player or AI action that changes sim state (e.g. set tariff, sign treaty, build factory). Covers the command payload, validation, apply logic, serialisation and tests.
---

# Add a command

Commands are the only way to change sim state from outside (architecture rule 5). They are what lockstep multiplayer sends, so every machine must accept or reject each one identically.

1. **Design.** Read the action's section in `docs/design.md`: who can issue it, what it targets, what it changes. Ask the user if it's unclear. Done when every field and every rejection rule traces to the design doc or an answer from the user.
2. **Type id.** Add the kind to `CommandType` (`src/Sim.Core/Commands/CommandType.cs`) with the next explicit number. Append only: existing values are never renumbered or reused (a removed kind leaves its number unused), so old command logs and saves stay readable.
3. **Payload.** Every kind shares the one fixed-size `Command` struct: `Target0`, `Target1` (int ids) and `Value0`, `Value1` (long; raw `Fixed` for fractional values). Document what each field means for this kind on its `CommandType` value, and add a factory method on `Command`. If the payload doesn't fit, adding a field to `Command` is a log and save format change: ask first, and update `Command_IsAPlainFixedSizeValue`.
4. **Validate.** Add a case to `CommandProcessor.Validate` returning a `CommandResult` reason code (add a new code at the end if none fits). Check every index is in range, every value is legal, applying it can't overflow `Fixed`, and the issuer is allowed to act (SPEC-010). Rejection is a normal outcome; validation never throws.
5. **Apply.** Add a case to `CommandProcessor.Apply`. `SimTick.Run` applies commands before the daily systems, in (player slot, sequence) order, each validated against the state left by the ones before it. Apply writes only `SimState` arrays.
6. **Serialise.** `CommandLogFile` writes every `Command` field by field, so a new kind needs nothing there. If you added a field to `Command`, add it to `CommandLogFile.Write` and `Read` and bump its version. Done when `SaveTests.CommandLog_RoundTripsAndReplaysIdentically` passes.
7. **Player feedback.** Note what the player needs to see when it succeeds or is rejected (the player agency pillar). List UI needs as follow-ups; build UI only if asked.
8. **Tests:**
   - validation rejects each kind of bad input (out-of-range ids, illegal values, overflow);
   - apply changes exactly the expected arrays;
   - a replayed log containing the command gives the same hash, and a log without it gives a different one.

   Then run the `determinism-check` skill.
