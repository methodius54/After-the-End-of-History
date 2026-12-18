using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Price floors (Phase 1 spec 9.6, SPEC-022; step 2.5c): support buying into the national stockpile.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A nation's floor on a good <b>binds</b> in a regional market while the market price is
    /// below it. Then, after clearing, the state buys its own sellers' unsold offers there at the
    /// floor into its stockpile (<c>Nations.Stockpile</c>), and tops up their sales so they
    /// receive at least the floor on everything they sold. Domestic buyers still pay the market
    /// price. The support buying counts as state-class demand in the day's price rule, so the gap
    /// rule lifts the regional price toward the floor (and neighbours' prices in a shared region);
    /// markup goods' prices come from their sellers' asks, so there the floor works through the
    /// top-up and through lower stocks (the inventory term of the markup).
    /// </para>
    /// <para>
    /// A floor has a <b>mode</b> (SPEC-027, <c>Nations.FloorMode</c>). As a <b>deficiency
    /// payment</b>, the above is all. With <b>intervention buying</b>, sellers sell to the state at
    /// the floor rather than to the market below it: before clearing, a share of each of the
    /// nation's sellers' offers is taken off the market into the stockpile, all of it while the
    /// price is 5% or more below the floor, falling linearly to none at the floor
    /// (<see cref="InterventionShare"/>, the mirror of the caps' fade). The market's supply falls,
    /// so the price rises and settles just below the floor; sales to the market get no top-up.
    /// Benchmark goods only (<see cref="CanIntervene"/>). Without stockpile releases (SG-024) a
    /// price that overshoots the floor (buyers restocking after the shortage) isn't pulled back.
    /// </para>
    /// <para>
    /// Every cost (support buying, top-ups, and storage at 0.1% of the stockpile's value at
    /// reference prices a month) is recorded in <c>Nations.FloorCost</c> and charged to the budget. STOPGAP(SG-022): storage paid
    /// to no one. STOPGAP(SG-024): the stockpile has no targets or releases yet.
    /// </para>
    /// <para>Nothing here runs unless some nation has a floor or a stockpile (<c>Scratch.FloorsActive</c>). No allocation.</para>
    /// </remarks>
    public static partial class Markets
    {
        /// <summary>The width of the intervention band below the floor, as a share of the floor (SPEC-027, like SPEC-026's 5%; *estimate*).</summary>
        private static readonly Fixed InterventionBand = Fixed.FromRatio(5, 100);

        /// <summary>
        /// The share of its offer a seller sells to the state under an intervention floor at
        /// market price <paramref name="price"/> (SPEC-027): 1 at (1 − band) × floor or below,
        /// falling linearly to 0 at the floor and above.
        /// </summary>
        public static Fixed InterventionShare(Fixed floor, Fixed price)
        {
            Fixed band = floor * InterventionBand;
            Fixed below = floor - price;
            if (below <= Fixed.Zero || band == Fixed.Zero)
                return Fixed.Zero;
            return below >= band ? Fixed.One : below / band;
        }

        /// <summary>
        /// Daily, before clearing (with the caps step): under binding intervention floors, the
        /// state buys its share of each of the nation's sellers' offers into the stockpile, taking
        /// it off the market's supply.
        /// </summary>
        private static void InterventionBuy(SimState state)
        {
            var scratch = state.Scratch;
            if (scratch.FloorsActive == 0)
                return;
            var data = state.Data;
            var nations = state.Nations;
            int lines = data.Lines.Count, products = data.Products.Count;
            for (int row = 0; row < state.Establishments.LineRowCount; row++)
            {
                Fixed offer = scratch.Offer[row];
                if (offer == Fixed.Zero)
                    continue;
                int s = row / lines;
                int product = data.Lines.Output[row - s * lines];
                int nation = state.States.Owner[s];
                int i = nation * products + product;
                if (nations.FloorMode[i] != FloorMode.Intervention)
                    continue;
                int m = RegionalMarket(state, s, product);
                Fixed floor = BindingFloor(state, nation, m);
                if (floor == Fixed.Zero)
                    continue;
                Fixed bought = offer * InterventionShare(floor, state.Markets.Price[m]);
                if (bought == Fixed.Zero)
                    continue;
                scratch.Offer[row] = offer - bought;
                state.Markets.Supply[m] -= bought;
                state.Establishments.OutputStock[row] -= bought;
                nations.Stockpile[i] += bought;
                scratch.FloorBought[row] += bought;
            }
        }

        /// <summary>
        /// Goods an intervention floor may target: benchmark-priced commodities, whose price the
        /// market sets (spec 9.1). Markup goods' prices come from sellers' costs, so buying their
        /// output never lifts the price and the state would buy it all for ever.
        /// </summary>
        public static bool CanIntervene(ProductTable products, int p) =>
            CanFloor(products, p) && products.Pricing[p] == PricingRegime.Benchmark;

        /// <summary>Storage per day: 0.1% of value a month over a 30-day month (spec 9.6).</summary>
        private const int StorageDivisor = 30_000;

        /// <summary>Products a floor may target: storable goods, that is goods other than housing (spec 9.6).</summary>
        public static bool CanFloor(ProductTable products, int p) =>
            products.Kind[p] == ProductKind.Good && products.Pricing[p] != PricingRegime.Rent;

        /// <summary>The nation's floor on the market's good if it binds today (floor above the market price), else 0.</summary>
        public static Fixed BindingFloor(SimState state, int nation, int market)
        {
            if (market < 0 || market >= state.Markets.RegionalCount)
                return Fixed.Zero;
            int products = state.Data.Products.Count;
            Fixed floor = state.Nations.PriceFloor[nation * products + market % products];
            return floor != Fixed.Zero && floor > state.Markets.Price[market] ? floor : Fixed.Zero;
        }

        /// <summary>
        /// With the pairs: whether any nation has a floor, a stockpile or yesterday's floor cost
        /// (<c>FloorsActive</c>); if so, today's floor costs start at the stockpiles' storage and
        /// the support counters are cleared.
        /// </summary>
        private static void MarkFloors(SimState state)
        {
            var scratch = state.Scratch;
            var nations = state.Nations;
            scratch.FloorsActive = 0;
            for (int i = 0; i < nations.PriceFloor.Length; i++)
            {
                if (nations.PriceFloor[i] != Fixed.Zero || nations.Stockpile[i] != Fixed.Zero || nations.FloorCost[i] != Fixed.Zero)
                {
                    scratch.FloorsActive = 1;
                    break;
                }
            }
            if (scratch.FloorsActive == 0)
                return;
            Array.Clear(scratch.FloorSupport, 0, scratch.FloorSupport.Length);
            Array.Clear(scratch.FloorBought, 0, scratch.FloorBought.Length);
            var products = state.Data.Products;
            for (int i = 0; i < nations.Stockpile.Length; i++)
            {
                Fixed stock = nations.Stockpile[i];
                nations.FloorCost[i] = stock == Fixed.Zero
                    ? Fixed.Zero
                    : Fixed.MulDiv(stock, products.ReferencePrice[i % products.Count], Fixed.FromInt(StorageDivisor));
            }
        }

        /// <summary>
        /// In <see cref="SellerQuantities"/>, once a seller's sales are known: under its nation's
        /// binding floor, the state buys its unsold offer into the stockpile.
        /// </summary>
        private static void SupportBuy(SimState state, int row, int stateId, int product, int market, Fixed unsold)
        {
            if (unsold <= Fixed.Zero)
                return;
            int nation = state.States.Owner[stateId];
            if (BindingFloor(state, nation, market) == Fixed.Zero)
                return;
            state.Establishments.OutputStock[row] -= unsold;
            state.Nations.Stockpile[nation * state.Data.Products.Count + product] += unsold;
            state.Scratch.FloorSupport[market] += unsold;
            state.Scratch.FloorBought[row] += unsold;
        }

        /// <summary>
        /// In <see cref="SellerPayments"/>: what the state pays a seller under its nation's binding
        /// floor (support buying at the floor, and the top-up of its sales to the floor), recorded
        /// as the floor's cost.
        /// </summary>
        private static Fixed FloorPayment(SimState state, int row, int nation, int product, int market, Fixed sold, Fixed takings)
        {
            Fixed floor = BindingFloor(state, nation, market);
            if (floor == Fixed.Zero)
                return Fixed.Zero;
            Fixed batch = state.Data.Products.Batch[product];
            Fixed topUp = state.Nations.FloorMode[nation * state.Data.Products.Count + product] == FloorMode.Deficiency
                ? Fixed.Max(Fixed.Zero, Fixed.MulDiv(sold, floor, batch) - takings)
                : Fixed.Zero; // intervention: market sales get the market price
            Fixed payment = topUp + Fixed.MulDiv(state.Scratch.FloorBought[row], floor, batch);
            state.Nations.FloorCost[nation * state.Data.Products.Count + product] += payment;
            return payment;
        }
    }
}
