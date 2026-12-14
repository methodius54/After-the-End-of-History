namespace Sim.Core.Stores
{
    /// <summary>
    /// Markets (Phase 1 spec 3, 9; SPEC-009 section 1). One per region per product, then one
    /// housing (rent) market per state:
    /// market id = region × product count + product, or <see cref="RegionalCount"/> + state for housing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The regional block is dense over every product so the networks (M2.4) slot in without a
    /// layout change. In M2.1 only goods markets clear: the rows for housing (which trades per
    /// state), networks and services stay at reference price and unused.
    /// </para>
    /// <para>
    /// Prices are per <b>batch</b> (spec 2.2): value = quantity × price ÷ batch. They start at
    /// reference price × batch and stay within 0.2–5× that (spec 9.2).
    /// </para>
    /// <para>
    /// Demand by buyer class (the spec's <c>DemandByClass[5]</c>) waits on SPEC-018: the spec
    /// doesn't name the five classes. Until then <see cref="Demand"/> is the total.
    /// </para>
    /// </remarks>
    public sealed class MarketStore
    {
        /// <summary>Number of markets: regions × products + states.</summary>
        public readonly int Count;
        /// <summary>Number of regional markets (regions × products); housing markets follow.</summary>
        public readonly int RegionalCount;

        /// <summary>Money units per batch. Written by <c>Systems.Markets</c> (gap rule).</summary>
        public readonly Fixed[] Price;
        /// <summary>Quantity offered today: output, plus a share of carried stock. Written by <c>Systems.Production</c>.</summary>
        public readonly Fixed[] Supply;
        /// <summary>Quantity wanted today by every buyer, the stand-in included. Written by <c>Systems.Production</c> and <c>Systems.Markets</c>.</summary>
        public readonly Fixed[] Demand;
        /// <summary>Share of today's demand served, 0 to 1. Written by <c>Systems.Markets</c>.</summary>
        public readonly Fixed[] FillRatio;
        /// <summary>
        /// STOPGAP(SG-012): what the stand-in final buyer takes a day at reference price, in the
        /// good's units. It stands in for pops, investment, state procurement and exports until
        /// those arrive (M3, M4, M6, M8). Set by the test world generator; never changes.
        /// </summary>
        public readonly Fixed[] StandInBase;
        /// <summary>
        /// Benchmark goods only (spec 9.1, 9.2): the market's regional basis, money units per
        /// batch, so price = world price + basis. Moves by 5% of the world price a day at full
        /// regional gap, within ±50% of it. Zero for every other market. Written by <c>Systems.Markets</c>.
        /// </summary>
        public readonly Fixed[] Basis;
        /// <summary>
        /// Per product: the world benchmark price, money units per batch (the spec's
        /// <c>Benchmark.WorldPrice</c>), moved by the gap rule on world supply and demand. Zero
        /// for goods not priced by benchmark. Written by <c>Systems.Markets</c>.
        /// </summary>
        public readonly Fixed[] WorldPrice;

        public MarketStore(int regionCount, int productCount, int stateCount)
        {
            RegionalCount = regionCount * productCount;
            Count = RegionalCount + stateCount;
            Price = new Fixed[Count];
            Supply = new Fixed[Count];
            Demand = new Fixed[Count];
            FillRatio = new Fixed[Count];
            StandInBase = new Fixed[Count];
            Basis = new Fixed[Count];
            WorldPrice = new Fixed[productCount];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Markets.Price", Price);
            visitor.Array("Markets.Supply", Supply);
            visitor.Array("Markets.Demand", Demand);
            visitor.Array("Markets.FillRatio", FillRatio);
            visitor.Array("Markets.StandInBase", StandInBase);
            visitor.Array("Markets.Basis", Basis);
            visitor.Array("Markets.WorldPrice", WorldPrice);
        }
    }
}
