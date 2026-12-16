using System;
using Sim.Core.Stores;
using Sim.Core.Systems;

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
            if (command.Type != CommandType.SetSubsidy && command.Type != CommandType.SetServicePublicShare
                    && command.Type != CommandType.SetPriceCap && command.Type != CommandType.SetPriceFloor)
                return CommandResult.UnknownType;
            // Every command so far is a nation's lever, acting on that nation only (spec 18).
            int nation = state.Slots.Nation[command.PlayerSlot];
            if (nation < 0)
                return CommandResult.SlotHasNoNation;

            switch (command.Type)
            {
                case CommandType.SetSubsidy:
                {
                    var products = state.Data.Products;
                    if (!IsIndex(command.Target0, products.Count) || !IsIndex(command.Target1, NationStore.SubsidyKinds))
                        return CommandResult.TargetOutOfRange;
                    if (!Markets.IsRegionalProduct(products, command.Target0))
                        return CommandResult.NotAllowed;
                    return IsShare(command.Value0) ? CommandResult.Ok : CommandResult.ValueOutOfRange;
                }

                case CommandType.SetPriceCap:
                {
                    var products = state.Data.Products;
                    if (!IsIndex(command.Target0, products.Count))
                        return CommandResult.TargetOutOfRange;
                    if (!Markets.CanCap(state.Data, command.Target0))
                        return CommandResult.NotAllowed;
                    if (command.Value0 == 0)
                        return CommandResult.Ok;
                    Fixed reference = products.ReferencePrice[command.Target0] * products.Batch[command.Target0];
                    if (command.Value0 < (reference / 5).Raw || command.Value0 > (reference * 5).Raw)
                        return CommandResult.ValueOutOfRange;
                    Fixed floor = state.Nations.PriceFloor[nation * products.Count + command.Target0];
                    return floor != Fixed.Zero && command.Value0 <= floor.Raw ? CommandResult.ConflictingPolicy : CommandResult.Ok;
                }

                case CommandType.SetPriceFloor:
                {
                    var products = state.Data.Products;
                    if (!IsIndex(command.Target0, products.Count) || !IsIndex(command.Target1, 2))
                        return CommandResult.TargetOutOfRange;
                    if (!Markets.CanFloor(products, command.Target0))
                        return CommandResult.NotAllowed;
                    if (command.Value0 != 0 && state.Nations.Regime[nation] == AllocationRegime.Planned
                        && command.Target1 != (int)FloorMode.Intervention)
                        return CommandResult.NotAllowed; // a planned economy procures at the floor
                    if (command.Value0 != 0 && command.Target1 == (int)FloorMode.Intervention && !Markets.CanIntervene(products, command.Target0))
                        return CommandResult.NotAllowed; // intervention lifts only market-set (benchmark) prices
                    if (command.Value0 == 0)
                        return CommandResult.Ok;
                    Fixed reference = products.ReferencePrice[command.Target0] * products.Batch[command.Target0];
                    if (command.Value0 < (reference / 5).Raw || command.Value0 > (reference * 5).Raw)
                        return CommandResult.ValueOutOfRange;
                    Fixed cap = state.Nations.PriceCap[nation * products.Count + command.Target0];
                    return cap != Fixed.Zero && command.Value0 >= cap.Raw ? CommandResult.ConflictingPolicy : CommandResult.Ok;
                }

                case CommandType.SetServicePublicShare:
                    if (!IsIndex(command.Target0, state.States.Count) || !IsIndex(command.Target1, state.Data.ServiceCount))
                        return CommandResult.TargetOutOfRange;
                    if (state.States.Owner[command.Target0] != nation)
                        return CommandResult.NotYourNation;
                    if (command.Target1 == Services.AdministrationCategory(state.Data))
                        return CommandResult.NotAllowed;
                    return IsShare(command.Value0) ? CommandResult.Ok : CommandResult.ValueOutOfRange;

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

        /// <summary>
        /// Applies a command that has passed validation. STOPGAP(SG-022): a policy takes full
        /// effect at once, with no admin coverage share or policy lag (spec 5.6, 5.10) until M6.
        /// </summary>
        private static void Apply(SimState state, in Command command)
        {
            switch (command.Type)
            {
                case CommandType.SetSubsidy:
                {
                    int nation = state.Slots.Nation[command.PlayerSlot];
                    int i = NationStore.SubsidyIndex(nation, command.Target0, state.Data.Products.Count, (SubsidyKind)command.Target1);
                    state.Nations.SubsidyRate[i] = Fixed.FromRaw(command.Value0);
                    break;
                }

                case CommandType.SetPriceCap:
                    state.Nations.PriceCap[state.Slots.Nation[command.PlayerSlot] * state.Data.Products.Count + command.Target0] = Fixed.FromRaw(command.Value0);
                    break;

                case CommandType.SetPriceFloor:
                {
                    int i = state.Slots.Nation[command.PlayerSlot] * state.Data.Products.Count + command.Target0;
                    state.Nations.PriceFloor[i] = Fixed.FromRaw(command.Value0);
                    state.Nations.FloorMode[i] = command.Value0 == 0 ? FloorMode.Deficiency : (FloorMode)command.Target1;
                    break;
                }

                case CommandType.SetServicePublicShare:
                    state.Services.ProvisionPublicShare[command.Target0 * state.Data.ServiceCount + command.Target1] = Fixed.FromRaw(command.Value0);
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

        /// <summary>A raw Fixed share: 0 to 1.</summary>
        private static bool IsShare(long raw) => raw >= 0 && raw <= Fixed.Scale;

        /// <summary>0 &lt;= index &lt; count, in one comparison: a negative int cast to uint is huge.</summary>
        private static bool IsIndex(int index, int count) => (uint)index < (uint)count;
    }
}
