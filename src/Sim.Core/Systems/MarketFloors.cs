using System;
using Sim.Core.Data;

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
    /// Every cost (support buying, top-ups, and storage at 0.1% of the stockpile's value at
    /// reference prices a month) is recorded in <c>Nations.FloorCost</c>. STOPGAP(SG-022): paid
    /// from nowhere until state budgets. STOPGAP(SG-024): the stockpile has no targets or releases yet.
    /// </para>
    /// <para>Nothing here runs unless some nation has a floor or a stockpile (<c>Scratch.FloorsActive</c>). No allocation.</para>
    /// </remarks>
    public static partial class Markets
    {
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
            state.Scratch.FloorBought[row] = unsold;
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
            Fixed topUp = Fixed.Max(Fixed.Zero, Fixed.MulDiv(sold, floor, batch) - takings);
            Fixed payment = topUp + Fixed.MulDiv(state.Scratch.FloorBought[row], floor, batch);
            state.Nations.FloorCost[nation * state.Data.Products.Count + product] += payment;
            return payment;
        }
    }
}
