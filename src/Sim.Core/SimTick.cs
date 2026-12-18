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
        public const int WeeklyBuckets = SimCalendar.TicksPerWeek;

        /// <summary>Monthly work is split into this many buckets, one per day.</summary>
        public const int MonthlyBuckets = SimCalendar.TicksPerMonth;

        /// <summary>Quarterly work is split into this many buckets, one per day.</summary>
        public const int QuarterlyBuckets = SimCalendar.TicksPerQuarter;

        /// <summary>Yearly work is split into this many buckets, one per day.</summary>
        public const int YearlyBuckets = SimCalendar.TicksPerYear;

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
            Production.Daily(state);
            Markets.Daily(state);
            Services.Daily(state);
            Spending.Daily(state);
            Incomes.Daily(state);
            NationBudgets.Daily(state);

            // 3. Weekly systems: today's 1/7 of the states, in ascending id.
            for (int s = FirstStateInBucket(tick, WeeklyBuckets); s < state.States.Count; s += WeeklyBuckets)
            {
                SyntheticLoad.WeeklyState(state, s); // STOPGAP(SG-005)
                Staffing.WeeklyState(state, s);
            }

            // 4. Monthly systems: today's 1/30 of the states, in ascending id, then today's 1/30 of
            // the corporations.
            for (int s = FirstStateInBucket(tick, MonthlyBuckets); s < state.States.Count; s += MonthlyBuckets)
            {
                SyntheticLoad.MonthlyState(state, s); // STOPGAP(SG-005)
                Contracts.MonthlyState(state, s);
                Labour.MonthlyState(state, s);
                Spending.MonthlyState(state, s);
            }
            Pricing.MeasureConcentration(state);
            for (int c = FirstStateInBucket(tick, MonthlyBuckets); c < state.Corporations.Count; c += MonthlyBuckets)
                Pricing.MonthlyCorporation(state, c);

            // Quarterly and yearly tiers (state jobs, then corporation jobs, in each tier) go
            // here, after monthly, when their first system lands. See "Tick order" in CLAUDE.md.

            // 5. Next day.
            state.Tick = tick + 1;
        }

        /// <summary>
        /// The lowest state id in today's bucket: see <see cref="SimCalendar.FirstInBucket"/>.
        /// </summary>
        public static int FirstStateInBucket(int tick, int buckets) => SimCalendar.FirstInBucket(tick, buckets);
    }
}
