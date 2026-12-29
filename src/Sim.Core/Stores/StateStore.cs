namespace Sim.Core.Stores
{
    /// <summary>
    /// Per-state data, one array element per state id. Each state owns a contiguous range of
    /// provinces, and through them a contiguous range of pops.
    /// </summary>
    public sealed class StateStore
    {
        /// <summary>Number of states. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>Owning nation index.</summary>
        public readonly int[] Owner;
        /// <summary>
        /// Yearly money wage per worker by occupation, in money units ($1,000):
        /// [state × <see cref="Data.DataCounts.Occupations"/> + occupation] (spec 8.4). Set at the
        /// start; the yearly wage round arrives in M3.
        /// </summary>
        public readonly Fixed[] Wage;
        /// <summary>Market region index (Phase 1 spec section 3, SPEC-009 section 1).</summary>
        public readonly int[] Region;
        public readonly int[] ProvinceStart;
        public readonly int[] ProvinceCount;
        /// <summary>First pop of the state's first province. Redundant with the province ranges, kept for staggered jobs.</summary>
        public readonly int[] PopStart;
        public readonly int[] PopCount;

        /// <summary>
        /// The household purse (SPEC-032): what each state's pops spend a day on each product,
        /// [state × product count + product], money units. For goods, housing and networks it is
        /// what the pops pay (at the price they face, after any pops subsidy); for services it is
        /// the value of their use at the service price, of which they pay the private share.
        /// Set on the state's monthly day by <c>Systems.Spending</c>; markets and services read it.
        /// </summary>
        public readonly Fixed[] HouseholdDemand;
        /// <summary>
        /// The purse's cash (SPEC-032), money units: the month's contributions from the state's
        /// pops, paid out daily for what they receive. Written by <c>Systems.Spending</c>.
        /// </summary>
        public readonly Fixed[] HouseholdCash;
        /// <summary>
        /// SPEC-039: the share of each state's households' public use of a service they buy
        /// privately this month, because the public part is waiting and they can afford it
        /// (spec 4.2's mixed provision), [state × service category count + category], 0 to 1.
        /// Weighted by the value of public use. Set on the state's monthly day by
        /// <c>Systems.Spending</c>; <c>Systems.Services</c> serves that part with the paying buyers.
        /// </summary>
        public readonly Fixed[] HouseholdPrivateShare;

        public StateStore(int count, int productCount, int serviceCount)
        {
            Count = count;
            HouseholdPrivateShare = new Fixed[count * serviceCount];
            HouseholdDemand = new Fixed[count * productCount];
            HouseholdCash = new Fixed[count];
            Owner = new int[count];
            Region = new int[count];
            Wage = new Fixed[count * Data.DataCounts.Occupations];
            ProvinceStart = new int[count];
            ProvinceCount = new int[count];
            PopStart = new int[count];
            PopCount = new int[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("States.Owner", Owner);
            visitor.Array("States.ProvinceStart", ProvinceStart);
            visitor.Array("States.ProvinceCount", ProvinceCount);
            visitor.Array("States.PopStart", PopStart);
            visitor.Array("States.PopCount", PopCount);
            visitor.Array("States.Region", Region);
            visitor.Array("States.Wage", Wage);
            visitor.Array("States.HouseholdDemand", HouseholdDemand);
            visitor.Array("States.HouseholdCash", HouseholdCash);
            visitor.Array("States.HouseholdPrivateShare", HouseholdPrivateShare);
        }
    }
}
