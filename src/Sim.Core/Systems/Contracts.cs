using Sim.Core.Data;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Rolling input contracts (Phase 1 spec 9.7). Each establishment buys a share of each
    /// input under contract, at a contract price indexed monthly to the market; contract
    /// buyers are served before spot buyers when a good is short (<see cref="Markets"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The contracted share is the spec's default: 30% for commodities (goods priced by world
    /// benchmark), 70% for everything else. STOPGAP(SG-020): fixed by good until corporations
    /// choose their own shares (M4).
    /// </para>
    /// <para>
    /// The spec indexes the contract price monthly to the 3-month average price. Each month
    /// the price moves a third of the way to today's market price: a running average over
    /// about three months, which needs no stored price history.
    /// </para>
    /// <para>No allocation.</para>
    /// </remarks>
    public static class Contracts
    {
        private static readonly Fixed CommodityShare = Fixed.FromRatio(3, 10);
        private static readonly Fixed OtherShare = Fixed.FromRatio(7, 10);
        private const int IndexingMonths = 3;

        /// <summary>The share of an order for <paramref name="product"/> bought under contract.</summary>
        public static Fixed Share(ProductTable products, int product) =>
            products.Pricing[product] == PricingRegime.Benchmark ? CommodityShare : OtherShare;

        /// <summary>The contracted part of an order; the rest is bought spot. Truncates, the same way everywhere.</summary>
        public static Fixed ContractPart(ProductTable products, int product, Fixed order) => order * Share(products, product);

        /// <summary>Monthly, per state: index every one of the state's contract prices a third of the way to the market price.</summary>
        public static void MonthlyState(SimState state, int stateId)
        {
            var slots = state.Data.StockSlots;
            var prices = state.Establishments.ContractPrice;
            int start = stateId * slots.TotalSlots;
            for (int k = 0; k < slots.TotalSlots; k++)
            {
                int m = Markets.RegionalMarket(state, stateId, slots.SlotProduct[k]);
                Fixed contract = prices[start + k];
                prices[start + k] = contract + (state.Markets.Price[m] - contract) / IndexingMonths;
            }
        }

        /// <summary>Sets every contract price to today's market price (the test world generator's starting point).</summary>
        public static void IndexAllToMarket(SimState state)
        {
            var slots = state.Data.StockSlots;
            for (int s = 0; s < state.States.Count; s++)
                for (int k = 0; k < slots.TotalSlots; k++)
                    state.Establishments.ContractPrice[s * slots.TotalSlots + k] =
                        state.Markets.Price[Markets.RegionalMarket(state, s, slots.SlotProduct[k])];
        }

        /// <summary>
        /// What an establishment pays per batch of <paramref name="product"/> on average today:
        /// the contracted share at its contract price, the rest at the market price. Under its
        /// nation's binding price cap, the cap, and contracts at no more than the cap (SPEC-023).
        /// </summary>
        public static Fixed BlendedPrice(SimState state, int stockRow, int market, int product)
        {
            Fixed share = Share(state.Data.Products, product);
            int nation = state.States.Owner[stockRow / state.Data.StockSlots.TotalSlots];
            Fixed cap = Markets.BindingCap(state, nation, market);
            Fixed spot = cap != Fixed.Zero ? cap : state.Markets.Price[market];
            Fixed contract = state.Establishments.ContractPrice[stockRow];
            if (cap != Fixed.Zero)
                contract = Fixed.Min(contract, cap);
            return contract * share + spot * (Fixed.One - share);
        }
    }
}
