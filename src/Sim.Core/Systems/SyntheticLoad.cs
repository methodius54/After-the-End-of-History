namespace Sim.Core.Systems
{
    // STOPGAP(SG-005): this whole file is a placeholder workload. See docs/stopgaps.md.

    /// <summary>
    /// Placeholder work with no game meaning. It exists so the Phase 0 budget benchmark measures
    /// something like real per-tick work: fixed-point maths over provinces daily and over pops
    /// weekly and monthly, plus RNG draws. Delete it when Phase 1 brings real systems.
    /// </summary>
    /// <remarks>
    /// Values stay inside their ranges (pop scales clamp to 0 to 10, and population changes are
    /// a random walk around zero), so a 10-year run can't overflow. The drifts pull back toward
    /// an interior balance (wealth and consciousness near 7.5, militancy near 2.5) rather than
    /// feeding each other, so the values don't all pin at 0 or 10 and turn the work trivial.
    /// </remarks>
    public static class SyntheticLoad
    {
        private static readonly Fixed Ten = Fixed.FromInt(10);
        private static readonly Fixed Five = Fixed.FromInt(5);
        private static readonly Fixed NinetyPercent = Fixed.FromRatio(9, 10);
        private static readonly Fixed TenPercent = Fixed.FromRatio(1, 10);
        private static readonly Fixed WeeklyDrift = Fixed.FromRatio(1, 100);
        private static readonly Fixed WeeklyPull = Fixed.FromRatio(2, 100);
        private static readonly Fixed MonthlyDrift = Fixed.FromRatio(2, 100);
        private static readonly Fixed MilitancySpike = Fixed.FromRatio(1, 2);
        private static readonly Fixed MilitancyDecay = Fixed.FromRatio(98, 100);

        /// <summary>Every province: move ProvinceScratch 10% of the way toward its pop count.</summary>
        public static void Daily(SimState state)
        {
            var scratch = state.Provinces.Scratch;
            var popCount = state.Provinces.PopCount;
            for (int p = 0; p < state.Provinces.Count; p++)
            {
                scratch[p] = scratch[p] * NinetyPercent + Fixed.FromInt(popCount[p]) * TenPercent;
            }
        }

        /// <summary>
        /// Every pop in one state: wealth drifts by (consciousness − militancy) / 100, and is
        /// pulled 2% of the way back toward 5.
        /// </summary>
        public static void WeeklyState(SimState state, int stateId)
        {
            int start = state.States.PopStart[stateId];
            int end = start + state.States.PopCount[stateId];
            var wealth = state.Pops.Wealth;
            var militancy = state.Pops.Militancy;
            var consciousness = state.Pops.Consciousness;

            for (int i = start; i < end; i++)
            {
                var drift = (consciousness[i] - militancy[i]) * WeeklyDrift + (Five - wealth[i]) * WeeklyPull;
                wealth[i] = Fixed.Clamp(wealth[i] + drift, Fixed.Zero, Ten);
            }
        }

        /// <summary>
        /// Every pop in one state: militancy spikes at random or decays; consciousness moves 2%
        /// of the way toward wealth; population takes a random step of up to ±0.1%.
        /// </summary>
        public static void MonthlyState(SimState state, int stateId)
        {
            int start = state.States.PopStart[stateId];
            int end = start + state.States.PopCount[stateId];
            var random = state.Random;
            var size = state.Pops.Size;
            var wealth = state.Pops.Wealth;
            var militancy = state.Pops.Militancy;
            var consciousness = state.Pops.Consciousness;

            for (int i = start; i < end; i++)
            {
                militancy[i] = random.Chance(TenPercent)
                    ? Fixed.Min(militancy[i] + MilitancySpike, Ten)
                    : militancy[i] * MilitancyDecay;

                consciousness[i] = Fixed.Clamp(consciousness[i] + (wealth[i] - consciousness[i]) * MonthlyDrift, Fixed.Zero, Ten);

                var rate = Fixed.FromRaw(random.NextInt(21) - 10); // −0.0010 to +0.0010
                long change = (Fixed.FromInt(size[i]) * rate).ToLongTruncated();
                long newSize = size[i] + change;
                size[i] = newSize < 0 ? 0 : (int)newSize; // zero-size pops are valid (D1)
            }
        }
    }
}
