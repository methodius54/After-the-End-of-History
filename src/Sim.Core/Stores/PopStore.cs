using Sim.Core.Data;

namespace Sim.Core.Stores
{
    /// <summary>
    /// Per-pop data, one array element per pop id (D1 in docs/phase1-plan.md). A pop is the
    /// people of one identity group (culture, language, religion) in one province with one
    /// occupation. Every identity group in a province has all 9 occupation pops, in
    /// <see cref="Occupation"/> order, so a pop's size can be zero and people change occupation
    /// by moving between existing pops. Education and age are shares inside the pop.
    /// Pops are contiguous by province.
    /// </summary>
    public sealed class PopStore
    {
        /// <summary>Number of pops. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>Province index the pop lives in.</summary>
        public readonly int[] Province;
        /// <summary>Number of people. Can be zero.</summary>
        public readonly int[] Size;
        /// <summary>The pop's <see cref="Data.Occupation"/>, matching its position in its identity group.</summary>
        public readonly byte[] Occupation;
        public readonly short[] Culture;
        public readonly short[] Language;
        public readonly byte[] Religion;
        /// <summary>
        /// Share of the pop at each <see cref="EducationLevel"/>, summing to 1:
        /// [pop × <see cref="DataCounts.EducationLevels"/> + level].
        /// </summary>
        public readonly Fixed[] EducationShare;
        /// <summary>Share of the pop of working age (Phase 1 spec 7.1, 8: labour force = size × working share).</summary>
        public readonly Fixed[] WorkingShare;
        /// <summary>Share of the pop that is retired.</summary>
        public readonly Fixed[] RetiredShare;
        /// <summary>
        /// People employed by establishments (spec 3's Pop.Employed). Written by
        /// <c>Systems.Staffing</c>: each state's hires in an occupation shared among its pops of
        /// that occupation by labour force, so the pops' total equals the establishments' staff.
        /// </summary>
        public readonly int[] Employed;
        /// <summary>
        /// Money held, in money units (spec 3's Pop.Deposits; plain cash until banks, M4, D5).
        /// Written by <c>Systems.Incomes</c>.
        /// </summary>
        public readonly Fixed[] Deposits;
        /// <summary>
        /// Income as a yearly rate, money units (spec 3's Pop.Income): each day's receipts × 360,
        /// smoothed over a month. Written by <c>Systems.Incomes</c>.
        /// </summary>
        public readonly Fixed[] Income;
        /// <summary>0 to 10 scale. STOPGAP(SG-005): placeholder used by the synthetic load until M3.</summary>
        public readonly Fixed[] Wealth;
        /// <summary>0 to 10 scale. STOPGAP(SG-005): placeholder scale until M3 (the spec's is 0 to 100).</summary>
        public readonly Fixed[] Militancy;
        /// <summary>0 to 10 scale. STOPGAP(SG-005): placeholder used by the synthetic load until M3.</summary>
        public readonly Fixed[] Consciousness;

        public PopStore(int count)
        {
            Count = count;
            Province = new int[count];
            Size = new int[count];
            Occupation = new byte[count];
            Culture = new short[count];
            Language = new short[count];
            Religion = new byte[count];
            EducationShare = new Fixed[count * DataCounts.EducationLevels];
            WorkingShare = new Fixed[count];
            RetiredShare = new Fixed[count];
            Employed = new int[count];
            Deposits = new Fixed[count];
            Income = new Fixed[count];
            Wealth = new Fixed[count];
            Militancy = new Fixed[count];
            Consciousness = new Fixed[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Pops.Province", Province);
            visitor.Array("Pops.Size", Size);
            visitor.Array("Pops.Occupation", Occupation);
            visitor.Array("Pops.Culture", Culture);
            visitor.Array("Pops.Language", Language);
            visitor.Array("Pops.Religion", Religion);
            visitor.Array("Pops.EducationShare", EducationShare);
            visitor.Array("Pops.WorkingShare", WorkingShare);
            visitor.Array("Pops.RetiredShare", RetiredShare);
            visitor.Array("Pops.Wealth", Wealth);
            visitor.Array("Pops.Militancy", Militancy);
            visitor.Array("Pops.Consciousness", Consciousness);
            visitor.Array("Pops.Employed", Employed);
            visitor.Array("Pops.Deposits", Deposits);
            visitor.Array("Pops.Income", Income);
        }
    }
}
