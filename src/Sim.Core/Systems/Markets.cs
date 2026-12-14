using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Daily, after <see cref="Production"/>: clear every goods market (regional, per good) and
    /// housing market (per state), settle at today's price, then move prices by the gap rule
    /// (Phase 1 spec 9.1, 9.2, 9.4).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Inputs.</b> Production leaves each line row's offer and each input stock row's order
    /// in <see cref="SimScratch"/>, and their totals in <see cref="MarketStore.Supply"/> and
    /// <see cref="MarketStore.Demand"/>. This job adds the stand-in buyer's demand.
    /// </para>
    /// <para>
    /// <b>Allocation.</b> One fill ratio per market. If supply covers demand, every buyer gets
    /// its order and sellers sell in proportion; otherwise every seller sells out and buyers get
    /// the same share of their orders, the stand-in buyer included. Shares are cumulative over
    /// sellers and buyers in ascending index order (truncation leftovers go to later ones), so
    /// the quantities sold and bought are equal to the last unit. The stand-in comes last in
    /// that order, so it takes the final leftovers. Allocation regimes (who is served first
    /// when short) arrive in M2.2.
    /// </para>
    /// <para>
    /// <b>Settlement.</b> At today's price: sellers' owners receive quantity × price ÷ batch and
    /// buyers' owners pay it. For markup goods each seller receives its own asking price and
    /// buyers pay the market's (the sellers' average). Unsold goods stay in stock; unsold housing is lost (it can't be
    /// stored).
    /// </para>
    /// <para>
    /// <b>Price.</b> The gap rule: g = (D − S) ÷ max(D, S); no move when |g| &lt; 1%; otherwise
    /// P += P × k × g, clamped to 0.2–5× reference. Benchmark goods (raw goods, fuels, metals,
    /// bulk chemicals) apply it to one world price on world supply and demand, and each
    /// region's price is the world price plus a basis that moves with the regional gap
    /// (<see cref="BasisRule"/>). Housing applies it per market. Markup goods
    /// (manufactured goods) don't: their price is the average of their sellers' asking prices,
    /// which corporations set monthly (<see cref="Pricing"/>, spec 9.3).
    /// </para>
    /// <para>
    /// STOPGAP(SG-012): the stand-in final buyer takes its base quantity × reference ÷ price (it
    /// spends a fixed amount), paid from nowhere.
    /// </para>
    /// <para>No allocation.</para>
    /// </remarks>
    public static class Markets
    {
        private static readonly Fixed DeadBand = Fixed.FromRatio(1, 100);
        private static readonly Fixed MinPriceFactor = Fixed.FromRatio(1, 5);
        private static readonly Fixed MaxPriceFactor = Fixed.FromInt(5);
        private static readonly Fixed BasisRate = Fixed.FromRatio(5, 100);
        private static readonly Fixed RateScale = Fixed.FromRaw(Fixed.Scale * Fixed.Scale);

        public static void Daily(SimState state)
        {
            AverageAskingPrices(state, state.Scratch.Offer);
            AddStandInDemand(state);
            SettleEstablishments(state);
            UpdatePrices(state);
        }

        /// <summary>
        /// The market a line row sells into, or -1 if its output isn't traded in a goods or
        /// housing market (networks and services, until M2.4).
        /// </summary>
        public static int OutputMarket(SimState state, int stateId, int product)
        {
            var products = state.Data.Products;
            if (products.Pricing[product] == PricingRegime.Rent)
                return state.Markets.RegionalCount + stateId;
            return StockSlotTable.IsStockable(products, product) ? RegionalMarket(state, stateId, product) : -1;
        }

        /// <summary>The regional market for <paramref name="product"/> in the state's region.</summary>
        public static int RegionalMarket(SimState state, int stateId, int product) =>
            state.States.Region[stateId] * state.Data.Products.Count + product;

        /// <summary>The good a market trades.</summary>
        public static int MarketProduct(SimState state, int market) =>
            market < state.Markets.RegionalCount
                ? market % state.Data.Products.Count
                : HousingProduct(state.Data.Products);

        /// <summary>True for the markets that clear: goods markets per region, and housing per state.</summary>
        public static bool Clears(SimState state, int market) =>
            market >= state.Markets.RegionalCount
            || StockSlotTable.IsStockable(state.Data.Products, market % state.Data.Products.Count);

        /// <summary>Reference price × batch: the market's starting price, in money units per batch.</summary>
        public static Fixed ReferenceBatchPrice(SimState state, int market)
        {
            int p = MarketProduct(state, market);
            return state.Data.Products.ReferencePrice[p] * state.Data.Products.Batch[p];
        }

        /// <summary>
        /// The gap rule (spec 9.2): the next price given today's supply and demand. P × k × g is
        /// computed as one product before truncating, so small moves aren't lost.
        /// </summary>
        public static Fixed GapRule(Fixed price, Fixed referenceBatchPrice, Fixed dailyRate, Fixed supply, Fixed demand)
        {
            Fixed larger = Fixed.Max(supply, demand);
            if (larger == Fixed.Zero)
                return price;
            Fixed gap = (demand - supply) / larger;
            if (Fixed.Abs(gap) < DeadBand)
                return price;
            Fixed move = Fixed.MulDiv(price, Fixed.FromRaw(dailyRate.Raw * gap.Raw), RateScale);
            return Fixed.Clamp(price + move, referenceBatchPrice * MinPriceFactor, referenceBatchPrice * MaxPriceFactor);
        }

        /// <summary>The stand-in buyer's demand today: base × reference ÷ price.</summary>
        public static Fixed StandInDemand(SimState state, int market)
        {
            Fixed baseQty = state.Markets.StandInBase[market];
            return baseQty == Fixed.Zero
                ? Fixed.Zero
                : Fixed.MulDiv(baseQty, ReferenceBatchPrice(state, market), state.Markets.Price[market]);
        }

        private static void AddStandInDemand(SimState state)
        {
            var markets = state.Markets;
            var scratch = state.Scratch;
            for (int m = 0; m < markets.Count; m++)
            {
                scratch.OfferedSoFar[m] = Fixed.Zero;
                scratch.SoldSoFar[m] = Fixed.Zero;
                scratch.OrderedSoFar[m] = Fixed.Zero;
                scratch.BoughtSoFar[m] = Fixed.Zero;
                if (!Clears(state, m))
                    continue;
                markets.Demand[m] += StandInDemand(state, m);
                Fixed demand = markets.Demand[m];
                markets.FillRatio[m] = demand <= markets.Supply[m] ? Fixed.One : markets.Supply[m] / demand;
            }
        }

        private static void SettleEstablishments(SimState state)
        {
            var data = state.Data;
            var est = state.Establishments;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var slots = data.StockSlots;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            int housing = HousingProduct(data.Products);

            for (int s = 0; s < state.States.Count; s++)
            {
                for (int b = 0; b < buildings; b++)
                {
                    int e = s * buildings + b;
                    Fixed cash = Fixed.Zero;

                    // Sales, one line row at a time.
                    int lineEnd = data.Buildings.LineStart[b] + data.Buildings.LineCount[b];
                    for (int l = data.Buildings.LineStart[b]; l < lineEnd; l++)
                    {
                        int row = s * lines + l;
                        Fixed offer = scratch.Offer[row];
                        if (offer == Fixed.Zero)
                            continue;
                        int product = data.Lines.Output[l];
                        int m = OutputMarket(state, s, product);
                        Fixed supply = markets.Supply[m], demand = markets.Demand[m];
                        Fixed sold;
                        if (supply <= demand)
                        {
                            sold = offer;
                        }
                        else
                        {
                            scratch.OfferedSoFar[m] += offer;
                            Fixed upTo = Fixed.MulDiv(scratch.OfferedSoFar[m], demand, supply);
                            sold = upTo - scratch.SoldSoFar[m];
                            scratch.SoldSoFar[m] = upTo;
                        }
                        est.OutputStock[row] = product == housing ? Fixed.Zero : est.OutputStock[row] - sold;
                        // Markup goods sell at the seller's own asking price; the rest at the market's.
                        Fixed price = data.Products.Pricing[product] == PricingRegime.Markup ? est.Price[row] : markets.Price[m];
                        cash += Fixed.MulDiv(sold, price, data.Products.Batch[product]);
                    }

                    // Purchases, one input stock slot at a time.
                    int slotStart = s * slots.TotalSlots + slots.BuildingStart[b];
                    for (int k = 0; k < slots.BuildingCount[b]; k++)
                    {
                        int stockRow = slotStart + k;
                        Fixed order = scratch.Order[stockRow];
                        if (order == Fixed.Zero)
                            continue;
                        int product = slots.SlotProduct[slots.BuildingStart[b] + k];
                        int m = RegionalMarket(state, s, product);
                        Fixed supply = markets.Supply[m], demand = markets.Demand[m];
                        Fixed bought;
                        if (demand <= supply)
                        {
                            bought = order;
                        }
                        else
                        {
                            scratch.OrderedSoFar[m] += order;
                            Fixed upTo = Fixed.MulDiv(scratch.OrderedSoFar[m], supply, demand);
                            bought = upTo - scratch.BoughtSoFar[m];
                            scratch.BoughtSoFar[m] = upTo;
                        }
                        est.InputStock[stockRow] += bought;
                        cash -= Fixed.MulDiv(bought, markets.Price[m], data.Products.Batch[product]);
                    }

                    if (cash != Fixed.Zero)
                        Production.PayOwners(state, e, cash);
                }
            }
        }

        private static void UpdatePrices(SimState state)
        {
            var markets = state.Markets;
            var products = state.Data.Products;
            int productCount = products.Count;

            // World supply and demand per benchmark good: the sum over its regional markets.
            Span<Fixed> worldSupply = stackalloc Fixed[productCount];
            Span<Fixed> worldDemand = stackalloc Fixed[productCount];
            for (int m = 0; m < markets.RegionalCount; m++)
            {
                int p = m % productCount;
                if (products.Pricing[p] != PricingRegime.Benchmark)
                    continue;
                worldSupply[p] += markets.Supply[m];
                worldDemand[p] += markets.Demand[m];
            }
            for (int p = 0; p < productCount; p++)
                if (products.Pricing[p] == PricingRegime.Benchmark)
                    markets.WorldPrice[p] = GapRule(markets.WorldPrice[p], products.ReferencePrice[p] * products.Batch[p],
                        products.DailyRate[p], worldSupply[p], worldDemand[p]);

            for (int m = 0; m < markets.Count; m++)
            {
                if (!Clears(state, m))
                    continue;
                // STOPGAP(SG-012): the stand-in buyer, last in the share-out, takes what is left
                // (its demand times the fill ratio, plus leftovers) and pays nobody: nothing to post.
                int p = MarketProduct(state, m);
                Fixed reference = ReferenceBatchPrice(state, m);
                if (products.Pricing[p] == PricingRegime.Benchmark)
                {
                    markets.Basis[m] = BasisRule(markets.Basis[m], markets.WorldPrice[p], markets.Supply[m], markets.Demand[m]);
                    markets.Price[m] = Fixed.Clamp(markets.WorldPrice[p] + markets.Basis[m],
                        reference * MinPriceFactor, reference * MaxPriceFactor);
                }
                else if (products.Pricing[p] != PricingRegime.Markup)
                {
                    // Housing (rent). Markup goods' prices come from their sellers' asks.
                    markets.Price[m] = GapRule(markets.Price[m], reference, products.DailyRate[p],
                        markets.Supply[m], markets.Demand[m]);
                }
            }
        }

        /// <summary>
        /// For markup goods: each regional market's price becomes the average of its sellers'
        /// asking prices (<c>Establishments.Price</c>), weighted by <paramref name="weight"/> per
        /// line row (today's offers in the daily job). Every seller sells the same share of its
        /// offer, so this is also the average price of what is sold, give or take truncation.
        /// Buyers and the stand-in pay it; a market with no weight keeps yesterday's price.
        /// Uses the <c>OfferedSoFar</c> and <c>SoldSoFar</c> scratch buffers, which
        /// <see cref="AddStandInDemand"/> clears again for settlement.
        /// </summary>
        public static void AverageAskingPrices(SimState state, Fixed[] weight)
        {
            var data = state.Data;
            var products = data.Products;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var lines = data.Lines;
            Fixed[] qty = scratch.OfferedSoFar, value = scratch.SoldSoFar;
            Array.Clear(qty, 0, qty.Length);
            Array.Clear(value, 0, value.Length);
            for (int row = 0; row < weight.Length; row++)
            {
                Fixed w = weight[row];
                if (w == Fixed.Zero)
                    continue;
                int line = row % lines.Count;
                int product = lines.Output[line];
                if (products.Pricing[product] != PricingRegime.Markup)
                    continue;
                int m = RegionalMarket(state, row / lines.Count, product);
                qty[m] += w;
                value[m] += Fixed.MulDiv(w, state.Establishments.Price[row], products.Batch[product]);
            }
            for (int m = 0; m < markets.RegionalCount; m++)
            {
                if (qty[m] == Fixed.Zero)
                    continue;
                int product = m % products.Count;
                Fixed reference = products.ReferencePrice[product] * products.Batch[product];
                markets.Price[m] = Fixed.Clamp(Fixed.MulDiv(value[m], products.Batch[product], qty[m]),
                    reference * MinPriceFactor, reference * MaxPriceFactor);
            }
        }

        /// <summary>
        /// The regional basis of a benchmark good (spec 9.2), shortage term only: it moves by
        /// 5% of the world price a day at full regional gap (no move inside the 1% dead band),
        /// within ±50% of the world price. STOPGAP(SG-015): no transport or tariff term until
        /// trade (M8).
        /// </summary>
        public static Fixed BasisRule(Fixed basis, Fixed worldPrice, Fixed supply, Fixed demand)
        {
            Fixed bound = worldPrice / 2;
            Fixed larger = Fixed.Max(supply, demand);
            if (larger != Fixed.Zero)
            {
                Fixed gap = (demand - supply) / larger;
                if (Fixed.Abs(gap) >= DeadBand)
                    basis += Fixed.MulDiv(worldPrice, Fixed.FromRaw(BasisRate.Raw * gap.Raw), RateScale);
            }
            return Fixed.Clamp(basis, -bound, bound);
        }

        /// <summary>The housing product (the only good priced as rent).</summary>
        public static int HousingProduct(ProductTable products)
        {
            for (int p = 0; p < products.Count; p++)
                if (products.Pricing[p] == PricingRegime.Rent)
                    return p;
            return -1;
        }
    }
}
