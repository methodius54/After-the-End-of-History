namespace Sim.Core.Commands
{
    /// <summary>
    /// One player or AI action, scheduled for a tick. This is what lockstep multiplayer sends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every kind of command uses this one fixed-size struct: a type tag plus generic payload
    /// fields (two targets, two values) whose meaning <see cref="CommandType"/> documents per
    /// kind. One struct type means the log is a plain array with no boxing, and every command
    /// serialises to the same number of bytes. If a future command needs more payload, add
    /// fields here (a save and log format change).
    /// </para>
    /// <para>
    /// Commands within a tick are applied in the order (player slot, sequence number).
    /// </para>
    /// </remarks>
    public readonly struct Command
    {
        /// <summary>The tick at whose start this command is applied.</summary>
        public readonly int Tick;
        /// <summary>The issuing player's slot.</summary>
        public readonly byte PlayerSlot;
        /// <summary>Per-player counter, increasing within a tick: orders a player's commands.</summary>
        public readonly int Sequence;
        public readonly CommandType Type;
        public readonly int Target0;
        public readonly int Target1;
        public readonly long Value0;
        public readonly long Value1;

        public Command(int tick, byte playerSlot, int sequence, CommandType type,
            int target0 = 0, int target1 = 0, long value0 = 0, long value1 = 0)
        {
            Tick = tick;
            PlayerSlot = playerSlot;
            Sequence = sequence;
            Type = type;
            Target0 = target0;
            Target1 = target1;
            Value0 = value0;
            Value1 = value1;
        }

        public static Command SetSubsidy(int tick, byte playerSlot, int sequence, int product, Stores.SubsidyKind kind, Fixed rate) =>
            new Command(tick, playerSlot, sequence, CommandType.SetSubsidy, target0: product, target1: (int)kind, value0: rate.Raw);

        public static Command SetPriceCap(int tick, byte playerSlot, int sequence, int product, Fixed capPerBatch) =>
            new Command(tick, playerSlot, sequence, CommandType.SetPriceCap, target0: product, value0: capPerBatch.Raw);

        public static Command SetPriceFloor(int tick, byte playerSlot, int sequence, int product, Fixed floorPerBatch,
            Stores.FloorMode mode = Stores.FloorMode.Deficiency) =>
            new Command(tick, playerSlot, sequence, CommandType.SetPriceFloor, target0: product, target1: (int)mode, value0: floorPerBatch.Raw);

        public static Command SetServicePublicShare(int tick, byte playerSlot, int sequence, int stateId, int category, Fixed share) =>
            new Command(tick, playerSlot, sequence, CommandType.SetServicePublicShare, target0: stateId, target1: category, value0: share.Raw);

        /// <summary>True if this command must come after <paramref name="other"/> in the log: (tick, slot, sequence) order.</summary>
        public bool ComesAfter(in Command other)
        {
            if (Tick != other.Tick) return Tick > other.Tick;
            if (PlayerSlot != other.PlayerSlot) return PlayerSlot > other.PlayerSlot;
            return Sequence > other.Sequence;
        }
    }
}
