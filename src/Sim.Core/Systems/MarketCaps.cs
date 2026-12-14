using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Price caps (Phase 1 spec 9.6, SPEC-023; step 2.5b): a cap is a domestic sub-market.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A nation's cap on a good <b>binds</b> in a regional market while the market price is above
    /// it. Then, in that market, the nation's own sellers serve its own buyers first, at the cap;
    /// foreign sellers don't sell to it (imports stop); any domestic surplus joins the rest of the
    /// region at the market price; and a shortage is rationed inside the nation: contracts
    /// first, then by its allocation regime (market: firms and pops pro rata; state-guided and
    /// planned: the priority list, other firms, then pops). Its buyers' contracts are paid at the
    /// lower of the contract price and the cap. Its pops are its slice of the stand-in buyer
    /// (SPEC-024), facing the cap.
    /// </para>
    /// <para>
    /// The <b>rest of the region</b> (the other nations, the stand-in's other slices and the
    /// capped nations' surplus) clears by the usual rules on its own supply and demand
    /// (<c>Scratch.RestSupply</c>, <c>RestDemand</c>, <c>RestContract</c>). Each capped nation's
    /// sub-market has its own money pool (<c>Scratch.CapPaid</c>), shared by its sellers by
    /// quantity, so the cap's cost falls on the capped nation's sellers and no one else.
    /// </para>
    /// <para>
    /// A market's <c>Supply</c>, <c>Demand</c> and <c>DemandByClass</c> stay its totals, capped
    /// nations included; <c>FillRatio</c> is everything served ÷ total demand. The price rule
    /// leaves out the capped nations' unserved demand (<c>Scratch.CapUnmet</c>): imports to them
    /// stopped, so it doesn't bid up the regional price.
    /// </para>
    /// <para>
    /// STOPGAP(SG-023): no black market (spec 15, SPEC-023's off-book share waits for admin
    /// coverage and friction), and sellers never end a contract a cap undercuts (no renewal
    /// decision exists yet). Networks can't be capped until the goods version is proven.
    /// </para>
    /// <para>Nothing here runs unless some nation has a cap (<c>Scratch.CapsActive</c>). No allocation.</para>
    /// </remarks>
    public static partial class Markets
    {
        /// <summary>Products a cap may target: goods other than housing (spec 9.6: networks later, housing uses rent control).</summary>
        public static bool CanCap(ProductTable products, int p) =>
            products.Kind[p] == ProductKind.Good && products.Pricing[p] != PricingRegime.Rent;

        /// <summary>The nation's cap on the market's good if it binds today (cap below the market price), else 0.</summary>
        public static Fixed BindingCap(SimState state, int nation, int market)
        {
            if (market >= state.Markets.RegionalCount)
                return Fixed.Zero;
            int products = state.Data.Products.Count;
            Fixed cap = state.Nations.PriceCap[nation * products + market % products];
            return cap != Fixed.Zero && cap < state.Markets.Price[market] ? cap : Fixed.Zero;
        }

        /// <summary>The price the nation's buyers pay in the market: its binding cap, or the market price.</summary>
        public static Fixed PriceFacedBy(SimState state, int nation, int market)
        {
            Fixed cap = BindingCap(state, nation, market);
            return cap != Fixed.Zero ? cap : state.Markets.Price[market];
        }

        /// <summary>True if some nation's cap binds in this market today (set with the pairs).</summary>
        private static bool IsCapped(SimState state, int market) =>
            state.Scratch.CapsActive != 0 && market < state.Markets.RegionalCount && state.Scratch.CappedMarket[market] != 0;

        /// <summary>The rest of the region's supply: everything, unless a cap binds.</summary>
        private static Fixed RestSupply(SimState state, int m) => IsCapped(state, m) ? state.Scratch.RestSupply[m] : state.Markets.Supply[m];

        /// <summary>The rest of the region's demand: everything, unless a cap binds.</summary>
        private static Fixed RestDemand(SimState state, int m) => IsCapped(state, m) ? state.Scratch.RestDemand[m] : state.Markets.Demand[m];

        /// <summary>The rest of the region's contract demand: all of it, unless a cap binds.</summary>
        private static Fixed RestContract(SimState state, int m) => IsCapped(state, m)
            ? state.Scratch.RestContract[m]
            : state.Markets.DemandByClass[m * MarketStore.BuyerClasses + (int)BuyerClass.Contract];

        /// <summary>The demand the price rule sees: total demand less capped nations' unserved demand.</summary>
        private static Fixed PriceDemand(SimState state, int m) =>
            IsCapped(state, m) ? state.Markets.Demand[m] - state.Scratch.CapUnmet[m] : state.Markets.Demand[m];

        /// <summary>
        /// With the pairs: whether any nation has a cap (<c>CapsActive</c>), and if so which
        /// regional goods markets have a binding one today, clearing those markets' sub-market
        /// counters for the binding nations.
        /// </summary>
        private static void MarkCappedMarkets(SimState state)
        {
            var scratch = state.Scratch;
            var caps = state.Nations.PriceCap;
            scratch.CapsActive = 0;
            for (int i = 0; i < caps.Length; i++)
            {
                if (caps[i] != Fixed.Zero)
                {
                    scratch.CapsActive = 1;
                    break;
                }
            }
            if (scratch.CapsActive == 0)
                return;
            var goods = state.Data.Products;
            int products = goods.Count;
            for (int m = 0; m < state.Markets.RegionalCount; m++)
            {
                scratch.CappedMarket[m] = 0;
                int region = m / products, product = m - region * products;
                if (!CanCap(goods, product))
                    continue;
                int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    if (BindingCap(state, scratch.PairNation[pair], m) == Fixed.Zero)
                        continue;
                    scratch.CappedMarket[m] = 1;
                    int g = pair * products + product;
                    scratch.CapSupply[g] = Fixed.Zero;
                    scratch.CapContract[g] = Fixed.Zero;
                    scratch.CapContractOrderedSoFar[g] = Fixed.Zero;
                    scratch.CapContractBoughtSoFar[g] = Fixed.Zero;
                    scratch.CapOfferedSoFar[g] = Fixed.Zero;
                    scratch.CapSoldSoFar[g] = Fixed.Zero;
                    scratch.CapPaid[g] = Fixed.Zero;
                    scratch.CapQtySoFar[g] = Fixed.Zero;
                    scratch.CapPaidSoFar[g] = Fixed.Zero;
                }
            }
        }

        /// <summary>
        /// Daily step "caps", after demand is collected: each binding nation's domestic supply,
        /// its sub-market's grants (contracts, priority and other firm spot, pops), and the rest
        /// of the region's supply, demand and contract demand.
        /// </summary>
        private static void ClearCappedMarkets(SimState state)
        {
            var scratch = state.Scratch;
            if (scratch.CapsActive == 0)
                return;
            var data = state.Data;
            var markets = state.Markets;
            int products = data.Products.Count;
            int lines = data.Lines.Count;
            int nations = state.NationCount;

            // Domestic supply: binding nations' sellers' offers.
            for (int row = 0; row < state.Establishments.LineRowCount; row++)
            {
                Fixed offer = scratch.Offer[row];
                if (offer == Fixed.Zero)
                    continue;
                int s = row / lines;
                int product = data.Lines.Output[row - s * lines];
                if (!CanCap(data.Products, product))
                    continue;
                int m = RegionalMarket(state, s, product);
                int nation = state.States.Owner[s];
                if (scratch.CappedMarket[m] == 0 || BindingCap(state, nation, m) == Fixed.Zero)
                    continue;
                scratch.CapSupply[scratch.PairOf[state.States.Region[s] * nations + nation] * products + product] += offer;
            }

            for (int m = 0; m < markets.RegionalCount; m++)
            {
                if (scratch.CappedMarket[m] == 0)
                    continue;
                int region = m / products, product = m - region * products;
                Fixed restSupply = markets.Supply[m], restDemand = markets.Demand[m];
                Fixed restContract = markets.DemandByClass[m * MarketStore.BuyerClasses + (int)BuyerClass.Contract];
                Fixed unmet = Fixed.Zero, served = Fixed.Zero;
                int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    int nation = scratch.PairNation[pair];
                    if (BindingCap(state, nation, m) == Fixed.Zero)
                        continue;
                    int g = pair * products + product;
                    Fixed contract = scratch.CapContract[g];
                    Fixed priority = scratch.PriorityDemand[g], other = scratch.OtherDemand[g];
                    Fixed pops = scratch.RegionPopulation[region] == Fixed.Zero ? Fixed.Zero : StandInSlice(state, m, pair, out _);
                    Fixed demand = contract + priority + other + pops;
                    Fixed supply = scratch.CapSupply[g];
                    scratch.CapPops[g] = pops;
                    if (supply >= demand)
                    {
                        scratch.CapContractGrant[g] = contract;
                        scratch.PriorityGrant[g] = priority;
                        scratch.OtherGrant[g] = other;
                        scratch.CapPopsGrant[g] = pops;
                        scratch.CapServed[g] = demand;
                    }
                    else
                    {
                        Fixed left = supply;
                        Fixed contractGrant = Fixed.Min(contract, left);
                        left -= contractGrant;
                        Fixed priorityGrant, otherGrant;
                        if (state.Nations.Regime[nation] == AllocationRegime.Market)
                        {
                            // Firm spot and pops pro rata (nobody is on a market nation's priority list).
                            Fixed firms = priority + other;
                            Fixed firmsGrant = firms + pops == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(left, firms, firms + pops);
                            priorityGrant = Fixed.Min(priority, firmsGrant);
                            otherGrant = firmsGrant - priorityGrant;
                        }
                        else
                        {
                            // State-guided and planned: the priority list, other firms, then pops.
                            priorityGrant = Fixed.Min(priority, left);
                            otherGrant = Fixed.Min(other, left - priorityGrant);
                        }
                        scratch.CapContractGrant[g] = contractGrant;
                        scratch.PriorityGrant[g] = priorityGrant;
                        scratch.OtherGrant[g] = otherGrant;
                        scratch.CapPopsGrant[g] = left - priorityGrant - otherGrant;
                        scratch.CapServed[g] = supply;
                    }
                    restSupply -= scratch.CapServed[g];
                    restDemand -= demand;
                    restContract -= contract;
                    unmet += demand - scratch.CapServed[g];
                    served += scratch.CapServed[g];
                }
                scratch.RestSupply[m] = restSupply;
                scratch.RestDemand[m] = restDemand;
                scratch.RestContract[m] = restContract;
                scratch.CapUnmet[m] = unmet;
                served += Fixed.Min(restSupply, restDemand);
                markets.FillRatio[m] = markets.Demand[m] == Fixed.Zero ? Fixed.One : Fixed.Min(Fixed.One, served / markets.Demand[m]);
            }
        }

        /// <summary>
        /// The group (pair × product) of a nation's capped sub-market in market <paramref name="m"/>,
        /// or -1 if the nation's cap doesn't bind there.
        /// </summary>
        private static int CappedGroup(SimState state, int nation, int m)
        {
            if (!IsCapped(state, m) || BindingCap(state, nation, m) == Fixed.Zero)
                return -1;
            int products = state.Data.Products.Count;
            int region = m / products;
            return state.Scratch.PairOf[region * state.NationCount + nation] * products + (m - region * products);
        }
    }
}
