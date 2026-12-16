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
        /// <summary>The slot controls no nation (a corporation slot), and the command needs one.</summary>
        SlotHasNoNation = 5,
        /// <summary>The target belongs to another nation (spec 18: a slot commands only its own nation).</summary>
        NotYourNation = 6,
        /// <summary>The lever doesn't apply to this target (a subsidy on a service, administration's public share).</summary>
        NotAllowed = 7,
        /// <summary>The value contradicts another of the nation's policies (a floor at or above its cap on the same good, or a cap at or below its floor).</summary>
        ConflictingPolicy = 8,
    }
}
