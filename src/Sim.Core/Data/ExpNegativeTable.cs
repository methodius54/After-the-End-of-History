namespace Sim.Core.Data
{
    /// <summary>
    /// e^(−x) for x from 0 to 10, tabulated at steps of 0.001 from <see cref="FixedMath.Exp"/>
    /// and read by linear interpolation. Built once with the static data, so tick code that
    /// reads an exponential for every pop every day (the benefit duration rule) needs no
    /// exponential and allocates nothing. Measured 2026-12-17: <see cref="FixedMath.Exp"/> in
    /// that rule cost 0.7 ms a day.
    /// </summary>
    public sealed class ExpNegativeTable
    {
        /// <summary>Steps per unit of x, and the range of x covered.</summary>
        private const int Steps = 1000, Range = 10;
        private const long RawPerStep = Fixed.Scale / Steps;
        private readonly Fixed[] _values = new Fixed[Steps * Range + 1];

        public ExpNegativeTable()
        {
            for (int k = 0; k < _values.Length; k++)
                _values[k] = FixedMath.Exp(-Fixed.FromRatio(k, Steps));
        }

        /// <summary>e^(−x): 1 for x ≤ 0, 0 from x = 10 (where e^(−x) is under 0.00005).</summary>
        public Fixed Of(Fixed x)
        {
            if (x.Raw <= 0)
                return Fixed.One;
            long step = x.Raw / RawPerStep;
            if (step >= Steps * Range)
                return Fixed.Zero;
            long within = x.Raw % RawPerStep;
            long low = _values[step].Raw, high = _values[step + 1].Raw;
            return Fixed.FromRaw(low - (low - high) * within / RawPerStep);
        }
    }
}
