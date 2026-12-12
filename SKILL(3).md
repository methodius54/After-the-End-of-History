---
name: add-command
description: Use when adding a new player or AI action that changes sim state (e.g. set tariff, sign treaty, build factory). Creates the command struct, validation, apply logic and tests.
---

# Add a command

Commands are the only way to change sim state from outside. They are what lockstep multiplayer sends.

1. Define a small `readonly struct` in `Sim.Core/Commands`: issuing country id, target ids, fixed-point values. No references, strings or floats.
2. Give it a stable numeric type id. Append only.
3. Serialisation: add it to the command log format (MessagePack). Round-trip test required.
4. Validation: a pure function `Validate(in State, in Cmd)` that returns a reason code. Invalid commands are rejected identically on every client.
5. Apply: runs at the scheduled tick, in the fixed command order (tick, then player slot, then sequence number).
6. Show its effect to the player: note what UI feedback it needs (agency pillar), but do not build UI unless asked.
7. Tests: validate rejects bad input; apply changes the expected arrays; replaying a log with the command gives the same hash.
8. Run `determinism-check`.
