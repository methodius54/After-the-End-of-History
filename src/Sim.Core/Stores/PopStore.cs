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
        /// People employed by establishments, in any job (spec 3's Pop.Employed), including the
        /// <see cref="Underemployed"/>. Written by <c>Systems.Labour</c> (hires) and
        /// <c>Systems.Staffing</c> (job losses). For each state and job occupation, the pops'
        /// people in those jobs add up to the establishments' staff (a load check).
        /// </summary>
        public readonly int[] Employed;
        /// <summary>
        /// People seeking work and without it (spec 3's Pop.Unemployed). The labour force is
        /// <see cref="Employed"/> + this. Written by <c>Systems.Labour</c> and <c>Systems.Staffing</c>.
        /// </summary>
        public readonly int[] Unemployed;
        /// <summary>
        /// Average months the pop's unemployed have been out of work (spec 3's
        /// Pop.MonthsUnemployed, 8.2, 8.5). Written monthly by <c>Systems.Labour</c>.
        /// </summary>
        public readonly Fixed[] MonthsUnemployed;
        /// <summary>
        /// Employed people working below their own occupation, in its fallback job
        /// (<c>Occupations.Fallback</c>; SPEC-032, spec 7.5 and 8.1). Part of <see cref="Employed"/>.
        /// </summary>
        public readonly int[] Underemployed;
        /// <summary>
        /// Shares of the working-age members by <see cref="EmploymentStatus"/>, summing to 1:
        /// [pop × <see cref="DataCounts.EmploymentStatuses"/> + status] (spec 3's
        /// Pop.EmploymentStatusShares, 8.2). Not seeking work is everyone of working age outside
        /// the labour force; the others split the labour force's kinds of work.
        /// </summary>
        public readonly Fixed[] EmploymentStatusShare;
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
        /// <summary>
        /// What the pop put into its state's household purse this month, money units (SPEC-032).
        /// Written by <c>Systems.Spending</c>, which refunds the purse's leftover by it.
        /// </summary>
        public readonly Fixed[] Contribution;
        /// <summary>
        /// Durables owned, in the product's units (cars, devices, tonnes), for the whole pop:
        /// [pop × <see cref="DataCounts.Durables"/> + durable], durables in
        /// <c>Budget.DurableProduct</c> order (spec 3's Pop.DurableStocks, 7.3). Written monthly by
        /// <c>Systems.Spending</c>; moves with people in <c>Labour.MovePeople</c>.
        /// </summary>
        public readonly Fixed[] DurableStocks;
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
            Unemployed = new int[count];
            MonthsUnemployed = new Fixed[count];
            Underemployed = new int[count];
            EmploymentStatusShare = new Fixed[count * DataCounts.EmploymentStatuses];
            Deposits = new Fixed[count];
            Income = new Fixed[count];
            Contribution = new Fixed[count];
            DurableStocks = new Fixed[count * DataCounts.Durables];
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
            visitor.Array("Pops.Unemployed", Unemployed);
            visitor.Array("Pops.MonthsUnemployed", MonthsUnemployed);
            visitor.Array("Pops.Underemployed", Underemployed);
            visitor.Array("Pops.EmploymentStatusShare", EmploymentStatusShare);
            visitor.Array("Pops.Contribution", Contribution);
            visitor.Array("Pops.DurableStocks", DurableStocks);
        }
    }
}
