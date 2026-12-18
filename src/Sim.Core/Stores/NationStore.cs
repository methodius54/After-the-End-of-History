namespace Sim.Core.Stores
{
    /// <summary>How a nation allocates a good in short supply (Phase 1 spec 9.7).</summary>
    public enum AllocationRegime : byte
    {
        /// <summary>Contract buyers first, then spot buyers by price (US, Europe, Japan, India).</summary>
        Market,
        /// <summary>A standing priority list of strategic sectors first, then everyone else (China, Russia, Gulf monarchies).</summary>
        StateGuided,
        /// <summary>
        /// The state sets prices and a full priority order. No nation starts planned and nothing
        /// switches regime yet: STOPGAP(SG-018) allocates it like <see cref="StateGuided"/> and
        /// leaves prices free until reforms and price controls exist.
        /// </summary>
        Planned,
    }

    /// <summary>
    /// The subsidy levers (Phase 1 spec 9.6, 9.8), as rates: shares of the value of a sale.
    /// Append only: the values index <see cref="NationStore.SubsidyRate"/> and the save format.
    /// </summary>
    public enum SubsidyKind : byte
    {
        /// <summary>The nation's sellers of the good get this share of their takings on top, from the state.</summary>
        Producer = 0,
        /// <summary>
        /// The nation's establishments (buyer classes 0 and 1, contract and firm spot) pay this
        /// share less for the good; the state pays it to the sellers, whose takings don't change.
        /// </summary>
        ConsumerFirms = 1,
        /// <summary>
        /// The nation's households (buyer class 2) face the price less this share. Until M3 that
        /// is the nation's slice of the stand-in buyer (SPEC-024), which then buys more.
        /// </summary>
        ConsumerPops = 2,
    }

    /// <summary>
    /// How a price floor supports sellers (spec 9.6, SPEC-027). Append only: the values are
    /// stored in <see cref="NationStore.FloorMode"/> and the save format.
    /// </summary>
    public enum FloorMode : byte
    {
        /// <summary>A deficiency payment: sellers sell to the market and the state tops their sales up to the floor (US farm-bill model).</summary>
        Deficiency = 0,
        /// <summary>
        /// Intervention buying: below the floor, sellers sell to the state at the floor instead
        /// of to the market, which takes supply off the market and lifts the price (EU before
        /// 1992, China's minimum purchase prices, India's MSP). A planned economy's only mode.
        /// </summary>
        Intervention = 1,
    }

    /// <summary>
    /// Nations (Phase 1 spec section 3, "Nation"). The allocation fields and the subsidy policies
    /// so far; budgets and the rest arrive with their systems.
    /// </summary>
    public sealed class NationStore
    {
        /// <summary>The nation's allocation regime (spec: <c>Nation.AllocationRegime</c>).</summary>
        public readonly AllocationRegime[] Regime;
        /// <summary>
        /// The nation's priority list (spec: <c>Nation.PriorityList</c>), by building type:
        /// [nation × building-type count + building], 1 if establishments of that type are served
        /// first when a good is short. Read only under the state-guided and planned regimes.
        /// </summary>
        public readonly byte[] Priority;

        /// <summary>Number of <see cref="SubsidyKind"/> values.</summary>
        public const int SubsidyKinds = 3;

        /// <summary>
        /// Subsidy rates (spec: <c>Nation.Policies</c>, subsidies), 0 to 1:
        /// [(nation × product count + product) × <see cref="SubsidyKinds"/> + kind]. Set by
        /// command; only goods (not housing) and networks can be subsidised.
        /// </summary>
        public readonly Fixed[] SubsidyRate;
        /// <summary>
        /// What each subsidy cost the state today, in money units, laid out like
        /// <see cref="SubsidyRate"/> (spec 9.6: every policy shows its budget cost). Written daily
        /// by <c>Systems.Markets</c>. Charged to <c>Nations.Budget</c> by <c>Systems.NationBudgets</c> (the pops subsidy only recorded); STOPGAP(SG-022): in full at once.
        /// </summary>
        public readonly Fixed[] PolicyCost;
        /// <summary>
        /// Price caps (spec: <c>Nation.Policies</c>, caps; 9.6, SPEC-023), money units per batch
        /// like <c>Markets.Price</c>, 0 for none: [nation × product count + product]. Goods only
        /// (not housing or networks). Binding while the regional price is above it.
        /// </summary>
        public readonly Fixed[] PriceCap;
        /// <summary>
        /// Price floors (spec: <c>Nation.Policies</c>, floors; 9.6, SPEC-022), money units per
        /// batch like <c>Markets.Price</c>, 0 for none: [nation × product count + product].
        /// Storable goods only (goods other than housing). Binding while the regional price is below
        /// it; below any cap the nation has on the same good.
        /// </summary>
        public readonly Fixed[] PriceFloor;
        /// <summary>How each floor supports sellers (<see cref="Stores.FloorMode"/>), laid out like <see cref="PriceFloor"/>; 0 where there is no floor.</summary>
        public readonly FloorMode[] FloorMode;
        /// <summary>
        /// The national stockpile (spec 9.6), in the good's units: [nation × product count +
        /// product]. Filled by floor support buying. STOPGAP(SG-024): no targets or releases yet.
        /// </summary>
        public readonly Fixed[] Stockpile;
        /// <summary>
        /// What each floor cost the state today, in money units: support buying, top-ups and the
        /// stockpile's storage, [nation × product count + product] (spec 9.6: every policy shows
        /// its budget cost). Written daily by <c>Systems.Markets</c>; charged to <c>Nations.Budget</c> by <c>Systems.NationBudgets</c>. STOPGAP(SG-022): storage is paid to no one.
        /// </summary>
        public readonly Fixed[] FloorCost;

        /// <summary>
        /// The nation's budget balance in money units (spec 3's <c>Nation.Budget</c>, plan D5):
        /// taxes in, benefits, pensions and policy costs out. Written daily by
        /// <c>Systems.NationBudgets</c>. May go negative until government bonds (M4).
        /// </summary>
        public readonly Fixed[] Budget;
        /// <summary>Top rate of personal income tax, 0 to 1 (spec 13.1; lower bands per SPEC-030). Policy.</summary>
        public readonly Fixed[] IncomeTaxTopRate;
        /// <summary>Payroll and social contributions as a share of formal wages, 0 to 1 (spec 13.1). Policy.</summary>
        public readonly Fixed[] PayrollTaxRate;
        /// <summary>Unemployment benefit as a share of the occupation wage, 0 to 1 (spec 8.5). Policy.</summary>
        public readonly Fixed[] BenefitReplacement;
        /// <summary>
        /// Months an unemployed person draws the benefit (spec 8.5). Policy. Applied by
        /// <c>Systems.Incomes</c> through each pop's average spell (step 3.4a).
        /// </summary>
        public readonly int[] BenefitMonths;
        /// <summary>Pay-as-you-go pension as a share of the occupation wage, 0 to 1 (spec 8.5). Policy.</summary>
        public readonly Fixed[] PensionReplacement;

        public NationStore(int count, int buildingCount, int productCount)
        {
            Budget = new Fixed[count];
            IncomeTaxTopRate = new Fixed[count];
            PayrollTaxRate = new Fixed[count];
            BenefitReplacement = new Fixed[count];
            BenefitMonths = new int[count];
            PensionReplacement = new Fixed[count];
            Regime = new AllocationRegime[count];
            Priority = new byte[count * buildingCount];
            SubsidyRate = new Fixed[count * productCount * SubsidyKinds];
            PolicyCost = new Fixed[count * productCount * SubsidyKinds];
            PriceCap = new Fixed[count * productCount];
            PriceFloor = new Fixed[count * productCount];
            FloorMode = new FloorMode[count * productCount];
            Stockpile = new Fixed[count * productCount];
            FloorCost = new Fixed[count * productCount];
        }

        /// <summary>The index of a nation's subsidy of one kind on one product.</summary>
        public static int SubsidyIndex(int nation, int product, int productCount, SubsidyKind kind) =>
            (nation * productCount + product) * SubsidyKinds + (int)kind;

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Nations.Regime", Regime);
            visitor.Array("Nations.Priority", Priority);
            visitor.Array("Nations.SubsidyRate", SubsidyRate);
            visitor.Array("Nations.PolicyCost", PolicyCost);
            visitor.Array("Nations.PriceCap", PriceCap);
            visitor.Array("Nations.PriceFloor", PriceFloor);
            visitor.Array("Nations.Stockpile", Stockpile);
            visitor.Array("Nations.FloorCost", FloorCost);
            visitor.Array("Nations.FloorMode", FloorMode);
            visitor.Array("Nations.Budget", Budget);
            visitor.Array("Nations.IncomeTaxTopRate", IncomeTaxTopRate);
            visitor.Array("Nations.PayrollTaxRate", PayrollTaxRate);
            visitor.Array("Nations.BenefitReplacement", BenefitReplacement);
            visitor.Array("Nations.BenefitMonths", BenefitMonths);
            visitor.Array("Nations.PensionReplacement", PensionReplacement);
        }
    }
}
