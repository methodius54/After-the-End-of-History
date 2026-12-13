namespace Sim.Core
{
    /// <summary>
    /// The sim calendar (SPEC-015): a month is 30 ticks, a quarter 90 and a year 360, so every
    /// cadence nests exactly. One tick is one day. Calendar dates shown to the player are for
    /// display only and never feed back into the sim.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Periodic work is staggered: a job keyed by entity id (a state id, or a corporation id)
    /// runs on the ticks where <c>id % period == tick % period</c>. Every entity therefore runs
    /// exactly once per period, and each day handles about 1/period of the entities.
    /// </para>
    /// <para>
    /// The spec's daily figures (for example 2,740 money units of output per level per day) are
    /// annual figures divided by 365. They are used as written. Rates quoted per year are
    /// applied per 360-tick sim year.
    /// </para>
    /// </remarks>
    public static class SimCalendar
    {
        public const int TicksPerWeek = 7;
        public const int TicksPerMonth = 30;
        public const int TicksPerQuarter = 90;
        public const int TicksPerYear = 360;

        /// <summary>
        /// The lowest entity id in today's bucket for a job with the given period: every id with
        /// <c>id % period == tick % period</c>, which is this id and every <paramref name="period"/>-th
        /// id after it. Depends on the tick alone, so there is no scheduler state to save.
        /// </summary>
        public static int FirstInBucket(int tick, int period) => tick % period;
    }
}
