namespace Sim.Core.Commands
{
    /// <summary>
    /// The outcome of validating a command. Rejection is a normal outcome (another player may
    /// send nonsense), and every machine reaches the same result for the same state and command.
    /// Append only, like <see cref="CommandType"/>.
    /// </summary>
    public enum CommandResult : byte
    {
        Ok = 0,
        UnknownType = 1,
        TargetOutOfRange = 2,
        ValueOutOfRange = 3,
        /// <summary>The command's player slot doesn't exist (Phase 1 spec section 18).</summary>
        UnknownSlot = 4,
    }
}
