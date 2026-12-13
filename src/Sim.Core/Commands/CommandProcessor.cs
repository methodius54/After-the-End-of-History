using System;

namespace Sim.Core.Commands
{
    /// <summary>
    /// Validates and applies a tick's commands. Called by <see cref="SimTick.Run"/> before any
    /// system runs. See the add-command skill for adding a command kind.
    /// </summary>
    public static class CommandProcessor
    {
        /// <summary>
        /// Whether the command is legal against the current state. Pure: reads the state, changes
        /// nothing, and never throws, whatever the command contains.
        /// </summary>
        /// <remarks>
        /// <c>in</c> passes the struct by read-only reference instead of copying its 40 bytes.
        /// Java has no equivalent, because Java passes objects by reference anyway.
        /// </remarks>
        public static CommandResult Validate(SimState state, in Command command)
        {
            if (command.PlayerSlot >= state.Slots.Count)
                return CommandResult.UnknownSlot;

            switch (command.Type)
            {
                case CommandType.DebugSetPopWealth: // STOPGAP(SG-006)
                    if (!IsIndex(command.Target0, state.Pops.Count))
                        return CommandResult.TargetOutOfRange;
                    if (command.Value0 < 0 || command.Value0 > 10 * Fixed.Scale)
                        return CommandResult.ValueOutOfRange;
                    return CommandResult.Ok;

                default:
                    return CommandResult.UnknownType;
            }
        }

        /// <summary>
        /// Validates and applies each command in order. Each is validated against the state left
        /// by the ones before it. Rejected commands change nothing.
        /// </summary>
        /// <param name="results">
        /// Optional: receives each command's result, for player feedback. Pass <c>default</c> to skip.
        /// </param>
        /// <exception cref="ArgumentException">
        /// The batch itself is wrong: a command for another tick, or commands out of (slot,
        /// sequence) order. That is a bug in the caller, not bad player input, so it throws
        /// before changing anything.
        /// </exception>
        public static void ApplyAll(SimState state, ReadOnlySpan<Command> commands, Span<CommandResult> results = default)
        {
            CheckBatch(state.Tick, commands);
            if (results.Length != 0 && results.Length < commands.Length)
                throw new ArgumentException("results must be empty or at least as long as commands.", nameof(results));

            for (int i = 0; i < commands.Length; i++)
            {
                CommandResult result = Validate(state, commands[i]);
                if (result == CommandResult.Ok)
                    Apply(state, commands[i]);
                if (results.Length != 0)
                    results[i] = result;
            }
        }

        /// <summary>Applies a command that has passed validation.</summary>
        private static void Apply(SimState state, in Command command)
        {
            switch (command.Type)
            {
                case CommandType.DebugSetPopWealth: // STOPGAP(SG-006)
                    state.Pops.Wealth[command.Target0] = Fixed.FromRaw(command.Value0);
                    break;
            }
        }

        private static void CheckBatch(int tick, ReadOnlySpan<Command> commands)
        {
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i].Tick != tick)
                    throw new ArgumentException($"Command {i} is for tick {commands[i].Tick}, but the state is at tick {tick}.", nameof(commands));
                if (i > 0 && !commands[i].ComesAfter(commands[i - 1]))
                    throw new ArgumentException($"Command {i} is out of (player slot, sequence) order.", nameof(commands));
            }
        }

        /// <summary>0 &lt;= index &lt; count, in one comparison: a negative int cast to uint is huge.</summary>
        private static bool IsIndex(int index, int count) => (uint)index < (uint)count;
    }
}
