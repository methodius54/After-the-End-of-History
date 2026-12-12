using System;
using Sim.Core.Commands;
using Sim.Core.Systems;

namespace Sim.Core
{
    /// <summary>
    /// Advances the simulation by one day. This is the only place systems are called, so the
    /// whole update order is visible here. See "Adding a system" and "Tick order" in CLAUDE.md.
    /// </summary>
    /// <remarks>
    /// The order is fixed and part of the determinism contract: the same state run through
    /// the same order always gives the same result. Systems are called directly (no interfaces,
    /// delegates or lists of systems), so a tick allocates nothing.
    /// </remarks>
    public static class SimTick
    {
        /// <summary>Weekly work is split into this many buckets, one per day.</summary>
        public const int WeeklyBuckets = 7;

        /// <summary>Monthly work is split into this many buckets, one per day.</summary>
        public const int MonthlyBuckets = 30;

        /// <summary>Runs day <c>state.Tick</c> with no commands, then increments <c>state.Tick</c>.</summary>
        public static void Run(SimState state) => Run(state, ReadOnlySpan<Command>.Empty);

        /// <summary>
        /// Runs day <c>state.Tick</c>, then increments <c>state.Tick</c>. A tick is a pure
        /// function of the state and this tick's commands.
        /// </summary>
        /// <param name="commands">
        /// This tick's commands in (player slot, sequence) order, e.g. <c>log.ForTick(state.Tick)</c>.
        /// </param>
        /// <param name="results">Optional: each command's validation result. Pass <c>default</c> to skip.</param>
        public static void Run(SimState state, ReadOnlySpan<Command> commands, Span<CommandResult> results = default)
        {
            int tick = state.Tick;

            // 1. This tick's commands, before any system runs.
            CommandProcessor.ApplyAll(state, commands, results);

            // 2. Daily systems.
            SyntheticLoad.Daily(state); // STOPGAP(SG-005)

            // 3. Weekly systems: today's 1/7 of the states, in ascending id.
            for (int s = FirstStateInBucket(tick, WeeklyBuckets); s < state.StateCount; s += WeeklyBuckets)
            {
                SyntheticLoad.WeeklyState(state, s); // STOPGAP(SG-005)
            }

            // 4. Monthly systems: today's 1/30 of the states, in ascending id.
            for (int s = FirstStateInBucket(tick, MonthlyBuckets); s < state.StateCount; s += MonthlyBuckets)
            {
                SyntheticLoad.MonthlyState(state, s); // STOPGAP(SG-005)
            }

            // 5. Next day.
            state.Tick = tick + 1;
        }

        /// <summary>
        /// The lowest state id in today's bucket. The bucket is every state with
        /// <c>stateId % buckets == tick % buckets</c>, so it is this id and every
        /// <paramref name="buckets"/>-th id after it. Depends on the tick alone, so there is no
        /// scheduler state to save.
        /// </summary>
        public static int FirstStateInBucket(int tick, int buckets) => tick % buckets;
    }
}
