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
    /// <para>
    /// <b>The fade (SPEC-026, resolved 2026-12-15).</b> Imports don't stop at once. While the
    /// market price is within 5% above the cap, the cheapest importers can still sell at the cap:
    /// the nation asks the rest of the region for a share s of its shortfall, s falling linearly
    /// from 1 at the cap to 0 at 1.05 × cap (<see cref="ImportShare"/>). That import demand
    /// competes in the rest of the region like any spot demand, and what is granted is served in
    /// the sub-market at the cap; its money moves to the regional pool, so the rest of the
    /// region's sellers share the discount. The price therefore settles a little above the cap
    /// with partial imports, instead of switching the cap on and off day by day.
    /// </para>
    /// <para>Nothing here runs unless some nation has a cap (<c>Scratch.CapsActive</c>). No allocation.</para>
    /// </remarks>
    public static partial class Markets
    {
        /// <summary>
        /// Products a cap may target: goods other than housing, and electricity (spec 9.6, SPEC-023:
        /// compute and telecoms can't be capped in Phase 1; housing uses rent control).
        /// </summary>
        public static bool CanCap(StaticData data, int p) =>
            (data.Products.Kind[p] == ProductKind.Good && data.Products.Pricing[p] != PricingRegime.Rent)
            || p == data.Recipes.ElectricityProduct;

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

        /// <summary>The width of the fade band above the cap, as a share of the cap (SPEC-026; *estimate*).</summary>
        private static readonly Fixed FadeBand = Fixed.FromRatio(5, 100);

        /// <summary>
        /// The share of a binding cap's shortfall still imported at market price
        /// <paramref name="price"/> (SPEC-026): 1 at the cap, falling linearly to 0 at
        /// (1 + band) × cap and above.
        /// </summary>
        public static Fixed ImportShare(Fixed cap, Fixed price)
        {
            Fixed band = cap * FadeBand;
            Fixed above = price - cap;
            if (above >= band || band == Fixed.Zero)
                return Fixed.Zero;
            return above <= Fixed.Zero ? Fixed.One : Fixed.One - above / band;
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

        /// <summary>The demand the price rule sees: total demand less capped nations' unserved demand, plus floor support buying (SPEC-022).</summary>
        private static Fixed PriceDemand(SimState state, int m) =>
            (IsCapped(state, m) ? state.Markets.Demand[m] - state.Scratch.CapUnmet[m] : state.Markets.Demand[m])
            + (state.Scratch.FloorsActive != 0 && m < state.Markets.RegionalCount ? state.Scratch.FloorSupport[m] : Fixed.Zero);

        /// <summary>
        /// With the pairs: whether any nation has a cap (<c>CapsActive</c>), and if so which
        /// regional markets have a binding one today, clearing those markets' sub-market counters
        /// for the binding nations. Electricity is marked with the network allocation
        /// (<paramref name="networks"/>, during Production) and goods with the daily markets, so
        /// neither pass wipes the other's sub-markets.
        /// </summary>
        private static void MarkCappedMarkets(SimState state, bool networks)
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
            int products = state.Data.Products.Count;
            for (int m = 0; m < state.Markets.RegionalCount; m++)
            {
                if (IsNetworkMarket(state, m) != networks)
                    continue;
                scratch.CappedMarket[m] = 0;
                int region = m / products, product = m - region * products;
                if (!CanCap(state.Data, product))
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
                    scratch.CapImportDemand[g] = Fixed.Zero;
                    scratch.CapImported[g] = Fixed.Zero;
                    scratch.CapTaken[g] = Fixed.Zero;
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
                if (data.Products.Kind[product] != ProductKind.Good || !CanCap(data, product))
                    continue; // goods only: electricity's sub-market is cleared with the network allocation
                int m = RegionalMarket(state, s, product);
                int nation = state.States.Owner[s];
                if (scratch.CappedMarket[m] == 0 || BindingCap(state, nation, m) == Fixed.Zero)
                    continue;
                scratch.CapSupply[scratch.PairOf[state.States.Region[s] * nations + nation] * products + product] += offer;
            }

            for (int m = 0; m < markets.RegionalCount; m++)
                if (scratch.CappedMarket[m] != 0 && !IsNetworkMarket(state, m))
                    ClearSubMarkets(state, m, markets.DemandByClass[m * MarketStore.BuyerClasses + (int)BuyerClass.Contract]);
        }

        /// <summary>
        /// One market with a binding cap: each binding nation's sub-market (its own sellers'
        /// supply, imports in the fade band, and its buyers' grants by class and regime), and the
        /// rest of the region's supply, demand and contract demand, which starts from
        /// <paramref name="contractDemand"/> (contracts for goods; the network producers' own
        /// draws for electricity, which play the contracts' part). Sets the market's fill ratio.
        /// </summary>
        private static void ClearSubMarkets(SimState state, int m, Fixed contractDemand)
        {
            var scratch = state.Scratch;
            var markets = state.Markets;
            int products = state.Data.Products.Count;
            {
                int region = m / products, product = m - region * products;
                Fixed restSupply = markets.Supply[m], restDemand = markets.Demand[m];
                Fixed restContract = contractDemand;
                int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
                // First pass: each binding nation's demand and its own sellers' supply. A surplus
                // joins the region; a shortfall asks the region for imports (the fade, SPEC-026).
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    int nation = scratch.PairNation[pair];
                    Fixed cap = BindingCap(state, nation, m);
                    if (cap == Fixed.Zero)
                        continue;
                    int g = pair * products + product;
                    Fixed contract = scratch.CapContract[g];
                    Fixed pops = scratch.RegionPopulation[region] == Fixed.Zero ? Fixed.Zero : StandInSlice(state, m, pair, out _);
                    Fixed demand = contract + scratch.PriorityDemand[g] + scratch.OtherDemand[g] + pops;
                    Fixed supply = scratch.CapSupply[g];
                    scratch.CapPops[g] = pops;
                    scratch.CapServed[g] = Fixed.Min(supply, demand);
                    Fixed imports = supply >= demand ? Fixed.Zero : (demand - supply) * ImportShare(cap, markets.Price[m]);
                    scratch.CapImportDemand[g] = imports;
                    restSupply -= scratch.CapServed[g];
                    restDemand += imports - demand;
                    restContract -= contract;
                }

                // The rest of the region's spot fill, which the import demand shares.
                Fixed spotSupply = restSupply - Fixed.Min(restContract, restSupply);
                Fixed spotDemand = restDemand - restContract;
                bool short_ = restDemand > restSupply && spotDemand > Fixed.Zero;

                // Second pass: imports granted, and the sub-market's grants out of domestic supply plus imports.
                Fixed unmet = Fixed.Zero, served = Fixed.Zero;
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    int nation = scratch.PairNation[pair];
                    if (BindingCap(state, nation, m) == Fixed.Zero)
                        continue;
                    int g = pair * products + product;
                    Fixed imports = scratch.CapImportDemand[g];
                    if (short_ && imports != Fixed.Zero)
                        imports = Fixed.MulDiv(imports, spotSupply, spotDemand);
                    scratch.CapImported[g] = imports;
                    Fixed contract = scratch.CapContract[g];
                    Fixed priority = scratch.PriorityDemand[g], other = scratch.OtherDemand[g];
                    Fixed pops = scratch.CapPops[g];
                    Fixed demand = contract + priority + other + pops;
                    Fixed supply = scratch.CapServed[g] + imports;
                    if (supply >= demand)
                    {
                        scratch.CapContractGrant[g] = contract;
                        scratch.PriorityGrant[g] = priority;
                        scratch.OtherGrant[g] = other;
                        scratch.CapPopsGrant[g] = pops;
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
                    }
                    Fixed got = Fixed.Min(supply, demand);
                    unmet += demand - got;
                    served += got;
                }
                scratch.RestSupply[m] = restSupply;
                scratch.RestDemand[m] = restDemand;
                scratch.RestContract[m] = restContract;
                scratch.CapUnmet[m] = unmet;
                // The imports are counted in the sub-markets' service; the rest serves its own buyers.
                Fixed importsServed = Fixed.Zero;
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                    if (BindingCap(state, scratch.PairNation[pair], m) != Fixed.Zero)
                        importsServed += scratch.CapImported[pair * products + product];
                served += Fixed.Max(Fixed.Zero, Fixed.Min(restSupply, restDemand) - importsServed);
                markets.FillRatio[m] = markets.Demand[m] == Fixed.Zero ? Fixed.One : Fixed.Min(Fixed.One, served / markets.Demand[m]);
            }
        }

        /// <summary>
        /// In <see cref="AllocateNetworks"/>, once demand is collected: each binding electricity
        /// cap's domestic supply, its own sellers' offers in the region.
        /// </summary>
        private static void CapNetworkSupply(SimState state)
        {
            var scratch = state.Scratch;
            var data = state.Data;
            int lines = data.Lines.Count, products = data.Products.Count, nations = state.NationCount;
            for (int row = 0; row < state.Establishments.LineRowCount; row++)
            {
                Fixed offer = scratch.Offer[row];
                if (offer == Fixed.Zero)
                    continue;
                int s = row / lines;
                int product = data.Lines.Output[row - s * lines];
                if (data.Products.Kind[product] != ProductKind.Network)
                    continue;
                int m = RegionalMarket(state, s, product);
                if (scratch.CappedMarket[m] == 0 || BindingCap(state, state.States.Owner[s], m) == Fixed.Zero)
                    continue;
                scratch.CapSupply[scratch.PairOf[state.States.Region[s] * nations + state.States.Owner[s]] * products + product] += offer;
            }
        }

        /// <summary>
        /// In <see cref="AllocateNetworks"/>, a network market with a binding cap: the binding
        /// nations' sub-markets, then the rest of the region shared out by the usual network rules
        /// (its producers' draws first, then its nations pro rata, the stand-in's share last).
        /// </summary>
        private static void AllocateCappedNetwork(SimState state, int m, Fixed standIn)
        {
            var scratch = state.Scratch;
            int products = state.Data.Products.Count;
            int region = m / products, product = m - region * products;
            ClearSubMarkets(state, m, scratch.ProducerDemand[m]);
            Fixed supply = scratch.RestSupply[m], demand = scratch.RestDemand[m], producers = scratch.RestContract[m];
            Fixed restStandIn = standIn, imports = Fixed.Zero;
            int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
            for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
            {
                if (BindingCap(state, scratch.PairNation[pair], m) == Fixed.Zero)
                    continue;
                int g = pair * products + product;
                restStandIn -= scratch.CapPops[g];
                imports += scratch.CapImported[g];
            }
            if (demand <= supply)
            {
                scratch.StandInGrant[m] = restStandIn;
                return;
            }
            Fixed rest = supply - Fixed.Min(producers, supply);
            Fixed others = demand - producers;
            Fixed cumulative = Fixed.Zero, granted = Fixed.Zero;
            for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
            {
                if (BindingCap(state, scratch.PairNation[pair], m) != Fixed.Zero)
                    continue; // served in its own sub-market
                int g = pair * products + product;
                Fixed priorityDemand = scratch.PriorityDemand[g];
                Fixed nationDemand = priorityDemand + scratch.OtherDemand[g];
                if (nationDemand == Fixed.Zero)
                    continue;
                cumulative += nationDemand;
                Fixed upTo = Fixed.MulDiv(cumulative, rest, others);
                Fixed share = upTo - granted;
                granted = upTo;
                Fixed toPriority = Fixed.Min(priorityDemand, share);
                scratch.PriorityGrant[g] = toPriority;
                scratch.OtherGrant[g] = share - toPriority;
            }
            scratch.StandInGrant[m] = Fixed.Max(Fixed.Zero, rest - granted - imports); // STOPGAP(SG-012): the stand-in takes the remainder
        }

        /// <summary>
        /// One establishment's electricity grant in a market with a binding cap: from its nation's
        /// sub-market if its cap binds, else from the rest of the region.
        /// </summary>
        private static Fixed CappedNetworkGrant(SimState state, int m, int nation, Fixed order, bool producer, bool priority, int group)
        {
            var scratch = state.Scratch;
            int g = CappedGroup(state, nation, m);
            if (g >= 0)
            {
                if (producer)
                    return ShareOut(order, scratch.CapContract[g], scratch.CapContractGrant[g], ref scratch.CapContractOrderedSoFar[g], ref scratch.CapContractBoughtSoFar[g]);
                return priority
                    ? ShareOut(order, scratch.PriorityDemand[g], scratch.PriorityGrant[g], ref scratch.PriorityOrderedSoFar[g], ref scratch.PriorityBoughtSoFar[g])
                    : ShareOut(order, scratch.OtherDemand[g], scratch.OtherGrant[g], ref scratch.OtherOrderedSoFar[g], ref scratch.OtherBoughtSoFar[g]);
            }
            Fixed supply = scratch.RestSupply[m];
            if (scratch.RestDemand[m] <= supply)
                return order;
            if (producer)
            {
                Fixed producers = scratch.RestContract[m];
                return ShareOut(order, producers, Fixed.Min(producers, supply), ref scratch.OrderedSoFar[m], ref scratch.BoughtSoFar[m]);
            }
            return priority
                ? ShareOut(order, scratch.PriorityDemand[group], scratch.PriorityGrant[group], ref scratch.PriorityOrderedSoFar[group], ref scratch.PriorityBoughtSoFar[group])
                : ShareOut(order, scratch.OtherDemand[group], scratch.OtherGrant[group], ref scratch.OtherOrderedSoFar[group], ref scratch.OtherBoughtSoFar[group]);
        }

        /// <summary>
        /// In settlement, once establishments' actual draws are known (they may draw less than
        /// their grant): each binding electricity cap's domestic sales and imports become what its
        /// buyers took, domestic first; the rest of the region's supply gets back what the nation's
        /// own sellers didn't sell at home, and <c>NetworkTaken</c> becomes the rest of the
        /// region's take (imports included).
        /// </summary>
        private static void SettleCappedNetworks(SimState state)
        {
            var scratch = state.Scratch;
            if (scratch.CapsActive == 0)
                return;
            int products = state.Data.Products.Count;
            for (int m = 0; m < state.Markets.RegionalCount; m++)
            {
                if (scratch.CappedMarket[m] == 0 || !IsNetworkMarket(state, m))
                    continue;
                int region = m / products, product = m - region * products;
                int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    if (BindingCap(state, scratch.PairNation[pair], m) == Fixed.Zero)
                        continue;
                    int g = pair * products + product;
                    Fixed taken = scratch.CapTaken[g] + scratch.CapPopsGrant[g];
                    Fixed domestic = Fixed.Min(scratch.CapServed[g], taken);
                    scratch.RestSupply[m] += scratch.CapServed[g] - domestic;
                    scratch.NetworkTaken[m] += scratch.CapPopsGrant[g] - domestic;
                    scratch.CapServed[g] = domestic;
                    scratch.CapImported[g] = taken - domestic;
                }
            }
        }

        /// <summary>
        /// Before sellers are paid (SPEC-026): the money capped buyers paid, at the cap, for
        /// imports moves from each sub-market's pool to its regional market's pool, in proportion
        /// to the imports' share of what the sub-market served. The domestic sellers keep the rest.
        /// </summary>
        private static void MoveImportPayments(SimState state)
        {
            var scratch = state.Scratch;
            if (scratch.CapsActive == 0)
                return;
            int products = state.Data.Products.Count;
            for (int m = 0; m < state.Markets.RegionalCount; m++)
            {
                if (scratch.CappedMarket[m] == 0)
                    continue;
                int region = m / products, product = m - region * products;
                int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    if (BindingCap(state, scratch.PairNation[pair], m) == Fixed.Zero)
                        continue;
                    int g = pair * products + product;
                    Fixed imported = scratch.CapImported[g];
                    if (imported == Fixed.Zero)
                        continue;
                    Fixed moved = Fixed.MulDiv(scratch.CapPaid[g], imported, scratch.CapServed[g] + imported);
                    scratch.CapPaid[g] -= moved;
                    scratch.BuyerPaid[m] += moved;
                }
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
