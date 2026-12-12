using System;

namespace Sim.Core.Commands
{
    /// <summary>
    /// The caller's record of every command, in (tick, player slot, sequence) order. The sim
    /// itself keeps no queue of future commands: the caller (tests, Bench, later Sim.Net) owns
    /// this log and hands <see cref="SimTick.Run"/> one tick's slice at a time. A save plus the
    /// log from the save's tick onward reproduces a game exactly.
    /// </summary>
    public sealed class CommandLog
    {
        private Command[] _commands;
        private int _count;

        public CommandLog(int initialCapacity = 256)
        {
            _commands = new Command[Math.Max(initialCapacity, 1)];
        }

        public int Count => _count;

        /// <summary>Every command, in order. A view of the log, not a copy.</summary>
        public ReadOnlySpan<Command> All => new ReadOnlySpan<Command>(_commands, 0, _count);

        /// <summary>
        /// Appends a command. It must come after the last one in (tick, slot, sequence) order:
        /// the host orders commands before they are logged. Grows the log if needed, so call
        /// this outside the tick.
        /// </summary>
        public void Add(in Command command)
        {
            if (_count > 0 && !command.ComesAfter(_commands[_count - 1]))
                throw new ArgumentException("Commands must be added in (tick, player slot, sequence) order.", nameof(command));

            if (_count == _commands.Length)
                Array.Resize(ref _commands, _commands.Length * 2);
            _commands[_count++] = command;
        }

        /// <summary>The commands scheduled for one tick, possibly none. Allocates nothing.</summary>
        public ReadOnlySpan<Command> ForTick(int tick)
        {
            int start = FirstIndexAtOrAfter(tick);
            int end = FirstIndexAtOrAfter(tick + 1);
            return new ReadOnlySpan<Command>(_commands, start, end - start);
        }

        /// <summary>Binary search: index of the first command whose tick is at least <paramref name="tick"/>.</summary>
        private int FirstIndexAtOrAfter(int tick)
        {
            int low = 0, high = _count;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (_commands[middle].Tick < tick)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }
}
