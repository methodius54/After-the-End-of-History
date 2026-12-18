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
    /// <b>Settlement.</b> Buyers pay the contract price for the contracted part of an order and
    /// today's market price for the rest; the stand-in pays the market price. Sellers share
    /// exactly what buyers paid, by the value of their sales at their own price (the asking
    /// price for markup goods), so money moves between establishments without leaking. Unsold goods stay in stock; unsold housing is lost (it can't be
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
    /// spends a fixed amount), paid from nowhere. Where a nation subsidises pops' purchases it is
    /// split into nations' slices by population, each facing its own price (SPEC-024).
    /// </para>
    /// <para>
    /// <b>Subsidies</b> (spec 9.6, 9.8; step 2.5a) move money in settlement, not quantities (except
    /// the pops slice above): a producer subsidy pays the nation's sellers a share of their
    /// takings on top; a consumer subsidy for firms takes a share off what the nation's
    /// establishments pay, sellers still getting the whole payment. Each day's cost is recorded
    /// in <c>Nations.PolicyCost</c>, which <c>Systems.NationBudgets</c> charges to the budget. STOPGAP(SG-022): in full at once.
    /// </para>
    /// <para>
    /// <b>Price caps</b> carve a nation's own sub-market out of a regional market while the price
    /// is above its cap (<c>MarketCaps.cs</c>); every step reads the rest of the region's
    /// supply and demand through <c>RestSupply</c> and <c>RestDemand</c>, which are the totals
    /// wherever no cap binds.
    /// </para>
    /// <para>No allocation.</para>
    /// </remarks>
    public static partial class Markets
    {
        private static readonly Fixed DeadBand = Fixed.FromRatio(1, 100);
        private static readonly Fixed MinPriceFactor = Fixed.FromRatio(1, 5);
        private static readonly Fixed MaxPriceFactor = Fixed.FromInt(5);
        private static readonly Fixed BasisRate = Fixed.FromRatio(5, 100);
        private static readonly Fixed RateScale = Fixed.FromRaw(Fixed.Scale * Fixed.Scale);

        public static void Daily(SimState state)
        {
            for (int step = 0; step < DailyStepNames.Length; step++)
                DailyStep(state, step);
        }

        /// <summary>
        /// The daily job's steps, in order. The one list of them: <see cref="Daily"/> runs them
        /// through <see cref="DailyStep"/>, and Bench times each one the same way.
        /// </summary>
        internal static readonly string[] DailyStepNames =
        {
            "asking prices", "pairs", "demand", "caps", "shortages",
            "seller qty", "buyers", "stand-in", "seller pay", // settlement (see SellerQuantities)
            "prices",
        };

        /// <summary>Runs step <paramref name="step"/> of the daily job (see <see cref="DailyStepNames"/>).</summary>
        internal static void DailyStep(SimState state, int step)
        {
            switch (step)
            {
                case 0: AverageAskingPrices(state, state.Scratch.Offer); break;
                case 1: BuildPairs(state, networks: false); MarkFloors(state); break;
                case 2: CollectDemand(state); break;
                case 3: InterventionBuy(state); ClearCappedMarkets(state); break;
                case 4: AllocateShortages(state); break;
                case 5: SellerQuantities(state); break;
                case 6: BuyerPurchases(state); break;
                case 7: StandInPayments(state); break;
                case 8: SellerPayments(state); break;
                case 9: UpdatePrices(state); break;
                default: throw new ArgumentOutOfRangeException(nameof(step));
            }
        }

        /// <summary>
        /// The market a line row sells into, or -1 if its output isn't traded in a goods,
        /// housing or network market (services, which clear in <see cref="Services"/>).
        /// </summary>
        public static int OutputMarket(SimState state, int stateId, int product)
        {
            var products = state.Data.Products;
            if (products.Pricing[product] == PricingRegime.Rent)
                return state.Markets.RegionalCount + stateId;
            return IsRegionalProduct(products, product) ? RegionalMarket(state, stateId, product) : -1;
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
            || IsRegionalProduct(state.Data.Products, market % state.Data.Products.Count);

        /// <summary>
        /// Products traded in a regional market: goods other than housing (a rent market per
        /// state), and the networks. Services clear in the services layer (<see cref="Services"/>).
        /// </summary>
        public static bool IsRegionalProduct(ProductTable products, int p) =>
            products.Kind[p] == ProductKind.Network
            || (products.Kind[p] == ProductKind.Good && products.Pricing[p] != PricingRegime.Rent);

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

        /// <summary>
        /// The stand-in buyer's demand today: base × reference ÷ price. Where a nation in the
        /// region subsidises pops' purchases of the good, or caps its price below the market's,
        /// the stand-in is split into the region's nations' slices by population (SPEC-024), each
        /// demanding its share of the base × reference ÷ the price it faces
        /// (<see cref="StandInSlice"/>), and this is their sum.
        /// </summary>
        public static Fixed StandInDemand(SimState state, int market)
        {
            Fixed baseQty = state.Markets.StandInBase[market];
            Fixed households = state.Scratch.HouseholdMoney[market];
            if (baseQty == Fixed.Zero && households == Fixed.Zero)
                return Fixed.Zero;
            if (!HasSlices(state, market))
                return ResidualDemand(state, market) + HouseholdQuantity(state, market, households, state.Markets.Price[market]);
            var scratch = state.Scratch;
            int region = market / state.Data.Products.Count;
            Fixed total = Fixed.Zero;
            int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
            for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                total += StandInSlice(state, market, pair, out _);
            return total;
        }

        /// <summary>The non-household part of the stand-in at the market price (STOPGAP(SG-012)).</summary>
        private static Fixed ResidualDemand(SimState state, int market)
        {
            Fixed baseQty = state.Markets.StandInBase[market];
            return baseQty == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(baseQty, ReferenceBatchPrice(state, market), state.Markets.Price[market]);
        }

        /// <summary>
        /// True if the stand-in in this market is split into slices today: a regional market,
        /// in a region with people, where a nation present subsidises pops' purchases of its
        /// good or has a binding cap on it.
        /// </summary>
        private static bool HasSlices(SimState state, int market)
        {
            var scratch = state.Scratch;
            if (scratch.SlicesActive == 0 || market >= state.Markets.RegionalCount)
                return false;
            int products = state.Data.Products.Count;
            int region = market / products, product = market - region * products;
            if (scratch.RegionPopulation[region] == Fixed.Zero)
                return false;
            if (IsCapped(state, market))
                return true;
            int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
            for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                if (state.Nations.SubsidyRate[NationStore.SubsidyIndex(scratch.PairNation[pair], product, products, SubsidyKind.ConsumerPops)] != Fixed.Zero)
                    return true;
            return false;
        }

        /// <summary>
        /// One nation's slice of the stand-in (SPEC-024): base × its population share ×
        /// reference ÷ the price it faces: the market price, or its binding cap, less its pops
        /// subsidy, no lower than 0.2× reference (the price floor, so a 100% subsidy doesn't
        /// divide by zero).
        /// </summary>
        private static Fixed StandInSlice(SimState state, int market, int pair, out Fixed rate) =>
            StandInSlice(state, market, pair, out rate, out _);

        /// <summary>
        /// <see cref="StandInSlice(SimState, int, int, out Fixed)"/>, also giving the households'
        /// part of the slice: their purses' money in the pair ÷ the price they face.
        /// </summary>
        private static Fixed StandInSlice(SimState state, int market, int pair, out Fixed rate, out Fixed households)
        {
            var scratch = state.Scratch;
            int products = state.Data.Products.Count;
            int region = market / products;
            Fixed reference = ReferenceBatchPrice(state, market);
            Fixed faced = PopsPrice(state, scratch.PairNation[pair], market, out rate);
            Fixed share = Fixed.MulDiv(state.Markets.StandInBase[market], scratch.PairPopulation[pair], scratch.RegionPopulation[region]);
            households = HouseholdQuantity(state, market, scratch.HouseholdPairMoney[pair * products + market - region * products], faced);
            return Fixed.MulDiv(share, reference, faced) + households;
        }

        /// <summary>
        /// The price per batch a nation's pops face in a market: the market price, or the
        /// nation's binding cap, less its pops subsidy (<paramref name="rate"/>), no lower than
        /// 0.2× reference (so a 100% subsidy doesn't divide by zero). Housing markets have
        /// neither caps nor subsidies.
        /// </summary>
        public static Fixed PopsPrice(SimState state, int nation, int market, out Fixed rate)
        {
            if (market >= state.Markets.RegionalCount)
            {
                rate = Fixed.Zero;
                return state.Markets.Price[market];
            }
            int products = state.Data.Products.Count;
            rate = state.Nations.SubsidyRate[NationStore.SubsidyIndex(nation, market % products, products, SubsidyKind.ConsumerPops)];
            Fixed price = PriceFacedBy(state, nation, market);
            if (rate == Fixed.Zero)
                return price;
            return Fixed.Max(price - price * rate, ReferenceBatchPrice(state, market) * MinPriceFactor);
        }

        /// <summary>True for a regional market in a network (electricity, compute, telecoms).</summary>
        public static bool IsNetworkMarket(SimState state, int market) =>
            market < state.Markets.RegionalCount
            && state.Data.Networks.IndexOf[market % state.Data.Products.Count] >= 0;

        /// <summary>
        /// Shares out today's network supply, called by Production between its passes, once the
        /// network producers have run and every establishment has ordered what it would draw.
        /// Networks can't be stored, so who gets them decides who runs today (Production's second
        /// pass runs each establishment on its grant). The rules are the goods rules (SPEC-018,
        /// spec 9.7) with the network producers' own draws in place of contracts: served first,
        /// then the rest pro rata between the region's nations and the stand-in buyer, then
        /// within each nation the priority list first (state-guided and planned regimes). Sets
        /// the networks' demand by class, total demand (the stand-in added) and fill ratio.
        /// </summary>
        public static void AllocateNetworks(SimState state)
        {
            var data = state.Data;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var networks = data.Networks;
            int networkCount = networks.Count;
            int buildings = data.Buildings.Count;
            int products = data.Products.Count;
            const int classes = MarketStore.BuyerClasses;
            BuildPairs(state, networks: true);

            for (int r = 0; r < state.Regions.Count; r++)
            {
                for (int n = 0; n < networkCount; n++)
                {
                    int m = r * products + networks.Product[n];
                    Array.Clear(markets.DemandByClass, m * classes, classes);
                    scratch.ProducerDemand[m] = Fixed.Zero;
                    scratch.OrderedSoFar[m] = Fixed.Zero;
                    scratch.BoughtSoFar[m] = Fixed.Zero;
                }
            }

            // Demand by group: producers, then each (region, nation) pair's priority and other buyers.
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int s = e / buildings, b = e - s * buildings;
                bool producer = networks.BuildingMakes[b] != 0;
                int marketBase = state.States.Region[s] * products;
                int groupBase = BuyerGroupBase(state, s, b, out bool priority);
                for (int n = 0; n < networkCount; n++)
                {
                    Fixed order = scratch.NetworkOrder[e * networkCount + n];
                    if (order == Fixed.Zero)
                        continue;
                    int product = networks.Product[n];
                    int m = marketBase + product;
                    markets.DemandByClass[m * classes + (int)BuyerClass.FirmSpot] += order;
                    int group = groupBase + product;
                    if (producer)
                    {
                        scratch.ProducerDemand[m] += order;
                        if (IsCapped(state, m) && BindingCap(state, state.States.Owner[s], m) != Fixed.Zero)
                            scratch.CapContract[group] += order; // its producers' own draws, served first in its sub-market
                        continue;
                    }
                    if (priority)
                        scratch.PriorityDemand[group] += order;
                    else
                        scratch.OtherDemand[group] += order;
                }
            }

            if (scratch.CapsActive != 0)
                CapNetworkSupply(state);

            // Each market's grants.
            for (int r = 0; r < state.Regions.Count; r++)
            {
                for (int n = 0; n < networkCount; n++)
                {
                    int product = networks.Product[n];
                    int m = r * products + product;
                    Fixed standIn = StandInDemand(state, m);
                    markets.DemandByClass[m * classes + (int)BuyerClass.Pops] += standIn;
                    markets.Demand[m] += standIn;
                    if (IsCapped(state, m))
                    {
                        AllocateCappedNetwork(state, m, standIn);
                        continue;
                    }
                    Fixed supply = markets.Supply[m], demand = markets.Demand[m];
                    if (demand <= supply)
                    {
                        markets.FillRatio[m] = Fixed.One;
                        scratch.StandInGrant[m] = standIn;
                        continue;
                    }
                    markets.FillRatio[m] = supply / demand;
                    Fixed producers = scratch.ProducerDemand[m];
                    Fixed rest = supply - Fixed.Min(producers, supply);
                    Fixed others = demand - producers;
                    Fixed cumulative = Fixed.Zero, granted = Fixed.Zero;
                    int pairEnd = scratch.RegionPairStart[r] + scratch.RegionPairCount[r];
                    for (int pair = scratch.RegionPairStart[r]; pair < pairEnd; pair++)
                    {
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
                    scratch.StandInGrant[m] = rest - granted; // STOPGAP(SG-012): the stand-in takes the remainder
                }
            }

            // Each establishment's grant (idle ones order nothing, and nobody reads their grant).
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int s = e / buildings, b = e - s * buildings;
                bool producer = networks.BuildingMakes[b] != 0;
                int marketBase = state.States.Region[s] * products;
                int groupBase = BuyerGroupBase(state, s, b, out bool priority);
                for (int n = 0; n < networkCount; n++)
                {
                    int i = e * networkCount + n;
                    Fixed order = scratch.NetworkOrder[i];
                    Fixed grant = order;
                    if (order != Fixed.Zero)
                    {
                        int product = networks.Product[n];
                        int m = marketBase + product;
                        if (IsCapped(state, m))
                            grant = CappedNetworkGrant(state, m, state.States.Owner[s], order, producer, priority, groupBase + product);
                        else if (markets.Demand[m] > markets.Supply[m])
                        {
                            if (producer)
                            {
                                Fixed producers = scratch.ProducerDemand[m];
                                grant = ShareOut(order, producers, Fixed.Min(producers, markets.Supply[m]),
                                    ref scratch.OrderedSoFar[m], ref scratch.BoughtSoFar[m]);
                            }
                            else
                            {
                                int g = groupBase + product;
                                grant = priority
                                    ? ShareOut(order, scratch.PriorityDemand[g], scratch.PriorityGrant[g], ref scratch.PriorityOrderedSoFar[g], ref scratch.PriorityBoughtSoFar[g])
                                    : ShareOut(order, scratch.OtherDemand[g], scratch.OtherGrant[g], ref scratch.OtherOrderedSoFar[g], ref scratch.OtherBoughtSoFar[g]);
                            }
                        }
                    }
                    scratch.NetworkGrant[i] = grant;
                }
            }
        }

        /// <summary>
        /// Numbers the (region, nation) pairs present today from the states' owners, region by
        /// region in ascending nation order, into the scratch pair tables.
        /// </summary>
        private static void BuildPairs(SimState state, bool networks)
        {
            var scratch = state.Scratch;
            int nations = state.NationCount;
            Array.Fill(scratch.PairOf, -1);
            for (int s = 0; s < state.States.Count; s++)
                scratch.PairOf[state.States.Region[s] * nations + state.States.Owner[s]] = 0; // present
            int pairs = 0;
            for (int r = 0; r < state.Regions.Count; r++)
            {
                scratch.RegionPairStart[r] = pairs;
                for (int n = 0; n < nations; n++)
                {
                    int i = r * nations + n;
                    if (scratch.PairOf[i] < 0)
                        continue;
                    scratch.PairOf[i] = pairs;
                    scratch.PairNation[pairs] = n;
                    pairs++;
                }
                scratch.RegionPairCount[r] = pairs - scratch.RegionPairStart[r];
            }
            MarkCappedMarkets(state, networks);
            CountPairPopulations(state, pairs);
            AddUpHouseholds(state, pairs);
            int used = pairs * state.Data.Products.Count;
            Array.Clear(scratch.PriorityDemand, 0, used);
            Array.Clear(scratch.OtherDemand, 0, used);
            Array.Clear(scratch.PriorityOrderedSoFar, 0, used);
            Array.Clear(scratch.PriorityBoughtSoFar, 0, used);
            Array.Clear(scratch.OtherOrderedSoFar, 0, used);
            Array.Clear(scratch.OtherBoughtSoFar, 0, used);
            Array.Clear(scratch.PriorityGrant, 0, used);
            Array.Clear(scratch.OtherGrant, 0, used);
        }

        /// <summary>
        /// The household purses' money a day in each market, and per pair and product while
        /// the stand-in is split into slices (3.3a): summed from <c>States.HouseholdDemand</c>.
        /// Services clear in <see cref="Services"/>, which reads the purses directly.
        /// </summary>
        private static void AddUpHouseholds(SimState state, int pairs)
        {
            var scratch = state.Scratch;
            int products = state.Data.Products.Count, nations = state.NationCount;
            bool slices = scratch.SlicesActive != 0;
            Array.Clear(scratch.HouseholdMoney, 0, scratch.HouseholdMoney.Length);
            if (slices)
                Array.Clear(scratch.HouseholdPairMoney, 0, pairs * products);
            var demand = state.States.HouseholdDemand;
            for (int st = 0; st < state.States.Count; st++)
            {
                int row = st * products;
                for (int p = 0; p < products; p++)
                {
                    Fixed money = demand[row + p];
                    if (money == Fixed.Zero)
                        continue;
                    int m = OutputMarket(state, st, p);
                    if (m < 0)
                        continue;
                    scratch.HouseholdMoney[m] += money;
                    if (slices && m < state.Markets.RegionalCount)
                        scratch.HouseholdPairMoney[scratch.PairOf[state.States.Region[st] * nations + state.States.Owner[st]] * products + p] += money;
                }
            }
        }

        /// <summary>Units the households' money buys at <paramref name="price"/> (per batch).</summary>
        private static Fixed HouseholdQuantity(SimState state, int market, Fixed money, Fixed price) =>
            money == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(money, state.Data.Products.Batch[MarketProduct(state, market)], price);

        /// <summary>
        /// Sets <see cref="SimScratch.SlicesActive"/>, and while any nation subsidises pops'
        /// purchases or has a price cap, counts the people in each pair and region (SPEC-024:
        /// recounted when used, so it follows population with no saved field).
        /// </summary>
        private static void CountPairPopulations(SimState state, int pairs)
        {
            var scratch = state.Scratch;
            var rates = state.Nations.SubsidyRate;
            scratch.SlicesActive = scratch.CapsActive;
            for (int i = (int)SubsidyKind.ConsumerPops; i < rates.Length && scratch.SlicesActive == 0; i += NationStore.SubsidyKinds)
                if (rates[i] != Fixed.Zero)
                    scratch.SlicesActive = 1;
            if (scratch.SlicesActive == 0)
                return;
            Array.Clear(scratch.PairPopulation, 0, pairs);
            Array.Clear(scratch.RegionPopulation, 0, state.Regions.Count);
            int nations = state.NationCount;
            for (int st = 0; st < state.States.Count; st++)
            {
                long people = 0;
                int popEnd = state.States.PopStart[st] + state.States.PopCount[st];
                for (int pop = state.States.PopStart[st]; pop < popEnd; pop++)
                    people += state.Pops.Size[pop];
                int region = state.States.Region[st];
                Fixed count = Fixed.FromInt(people);
                scratch.PairPopulation[scratch.PairOf[region * nations + state.States.Owner[st]]] += count;
                scratch.RegionPopulation[region] += count;
            }
        }

        /// <summary>
        /// Where an establishment's buyer groups start: a group is its (region, nation) pair and
        /// the good, so the group of an order for product p is this + p. Also whether the
        /// establishment is on its nation's priority list (state-guided and planned regimes only).
        /// The same for every order of the establishment, so callers look it up once.
        /// </summary>
        private static int BuyerGroupBase(SimState state, int stateId, int building, out bool priority)
        {
            int nation = state.States.Owner[stateId];
            priority = state.Nations.Regime[nation] != AllocationRegime.Market
                       && state.Nations.Priority[nation * state.Data.Buildings.Count + building] != 0;
            int pair = state.Scratch.PairOf[state.States.Region[stateId] * state.NationCount + nation];
            return pair * state.Data.Products.Count;
        }

        /// <summary>
        /// Demand by buyer class and by buyer group: establishments' orders (firm spot), then the
        /// stand-in buyer (recorded as pops, STOPGAP(SG-012)), added to the totals Production left
        /// in <see cref="MarketStore.Demand"/>. Sets each market's overall fill ratio and clears
        /// its share-out counters.
        /// </summary>
        private static void CollectDemand(SimState state)
        {
            var data = state.Data;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var slots = data.StockSlots;
            int buildings = data.Buildings.Count;
            int products = data.Products.Count;
            const int classes = MarketStore.BuyerClasses;
            // Networks were shared out by AllocateNetworks during production; their demand stands.
            for (int m = 0; m < markets.Count; m++)
                if (!IsNetworkMarket(state, m))
                    Array.Clear(markets.DemandByClass, m * classes, classes);

            // Idle establishments order nothing: only the active ones.
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int s = e / buildings, b = e - s * buildings;
                int marketBase = state.States.Region[s] * products;
                int slotStart = s * slots.TotalSlots + slots.BuildingStart[b];
                int groupBase = BuyerGroupBase(state, s, b, out bool priority);
                for (int k = 0; k < slots.BuildingCount[b]; k++)
                {
                    Fixed order = scratch.Order[slotStart + k];
                    if (order == Fixed.Zero)
                        continue;
                    int product = slots.SlotProduct[slots.BuildingStart[b] + k];
                    int m = marketBase + product;
                    Fixed contract = Contracts.ContractPart(data.Products, product, order);
                    Fixed spot = order - contract;
                    markets.DemandByClass[m * classes + (int)BuyerClass.Contract] += contract;
                    markets.DemandByClass[m * classes + (int)BuyerClass.FirmSpot] += spot;
                    int group = groupBase + product;
                    if (priority)
                        scratch.PriorityDemand[group] += spot;
                    else
                        scratch.OtherDemand[group] += spot;
                    if (IsCapped(state, m) && BindingCap(state, state.States.Owner[s], m) != Fixed.Zero)
                        scratch.CapContract[group] += contract;
                }
            }

            // Networks: what was actually taken, the stand-in's grant and what establishments drew.
            var networks = data.Networks;
            for (int r = 0; r < state.Regions.Count; r++)
                for (int n = 0; n < networks.Count; n++)
                {
                    int m = r * data.Products.Count + networks.Product[n];
                    scratch.NetworkTaken[m] = scratch.StandInGrant[m];
                }
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                for (int n = 0; n < networks.Count; n++)
                {
                    Fixed drawn = scratch.NetworkOrder[e * networks.Count + n];
                    if (drawn == Fixed.Zero)
                        continue;
                    int m = RegionalMarket(state, e / buildings, networks.Product[n]);
                    scratch.NetworkTaken[m] += drawn;
                    int g = CappedGroup(state, state.States.Owner[e / buildings], m);
                    if (g >= 0)
                        scratch.CapTaken[g] += drawn;
                }
            }
            SettleCappedNetworks(state);

            for (int m = 0; m < markets.Count; m++)
            {
                scratch.OfferedSoFar[m] = Fixed.Zero;
                scratch.SoldSoFar[m] = Fixed.Zero;
                scratch.OrderedSoFar[m] = Fixed.Zero;
                scratch.BoughtSoFar[m] = Fixed.Zero;
                scratch.MarketSold[m] = Fixed.Zero;
                scratch.MarketBought[m] = Fixed.Zero;
                scratch.SellerValue[m] = Fixed.Zero;
                scratch.BuyerPaid[m] = Fixed.Zero;
                scratch.ValueSoFar[m] = Fixed.Zero;
                scratch.PaidSoFar[m] = Fixed.Zero;
                if (!Clears(state, m) || IsNetworkMarket(state, m))
                    continue;
                Fixed standIn = StandInDemand(state, m);
                markets.DemandByClass[m * classes + (int)BuyerClass.Pops] += standIn;
                markets.Demand[m] += standIn;
                Fixed demand = markets.Demand[m];
                markets.FillRatio[m] = demand <= markets.Supply[m] ? Fixed.One : markets.Supply[m] / demand;
            }
        }

        /// <summary>
        /// For every regional goods market short today (supply below demand), shares the supply
        /// out by SPEC-018 and spec 9.7, each step with a cumulative, truncating share-out so the
        /// grants add up exactly:
        /// <list type="number">
        /// <item>Contracts first: all of them if supply allows, otherwise one ratio for every
        /// contract buyer and nothing for spot.</item>
        /// <item>The rest pro rata between the nations present in the region, by their
        /// establishments' spot demand, and the stand-in buyer (which takes the remainder).</item>
        /// <item>Inside each nation: priority-list buyers first, then the others (state-guided
        /// and planned); under the market regime nobody is on the list, so all share one ratio.</item>
        /// </list>
        /// SPEC-018 serves contracts before the priority list; spec 9.7 had state-guided nations
        /// serve the list first. SPEC-018 is the later answer. STOPGAP(SG-019): made-to-order
        /// goods are rationed here too, rather than queued as order backlogs (spec 9.4).
        /// </summary>
        private static void AllocateShortages(SimState state)
        {
            var markets = state.Markets;
            var scratch = state.Scratch;
            int products = state.Data.Products.Count;
            for (int m = 0; m < markets.RegionalCount; m++)
            {
                Fixed supply = RestSupply(state, m), demand = RestDemand(state, m);
                if (demand <= supply || !Clears(state, m) || IsNetworkMarket(state, m))
                    continue;
                int region = m / products, product = m - region * products;
                bool capped = IsCapped(state, m);
                Fixed contract = RestContract(state, m);
                Fixed spotSupply = supply - Fixed.Min(contract, supply);
                Fixed spotDemand = demand - contract;
                Fixed cumulative = Fixed.Zero, granted = Fixed.Zero;
                int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
                for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
                {
                    if (capped && BindingCap(state, scratch.PairNation[pair], m) != Fixed.Zero)
                        continue; // served in its own sub-market (ClearCappedMarkets)
                    int g = pair * products + product;
                    Fixed priorityDemand = scratch.PriorityDemand[g];
                    Fixed nationDemand = priorityDemand + scratch.OtherDemand[g];
                    if (nationDemand == Fixed.Zero)
                        continue;
                    cumulative += nationDemand;
                    Fixed upTo = Fixed.MulDiv(cumulative, spotSupply, spotDemand);
                    Fixed share = upTo - granted;
                    granted = upTo;
                    Fixed toPriority = Fixed.Min(priorityDemand, share);
                    scratch.PriorityGrant[g] = toPriority;
                    scratch.OtherGrant[g] = share - toPriority;
                }
                // STOPGAP(SG-012): the stand-in takes spotSupply - granted, the remainder.
            }
        }

        /// <summary>A seller's own price for its sales: its ask for markup goods, else the market price.</summary>
        private static Fixed SellerPrice(SimState state, int row, int product, int market) =>
            state.Data.Products.Pricing[product] == PricingRegime.Markup ? state.Establishments.Price[row] : state.Markets.Price[market];

        /// <summary>
        /// Settlement, daily steps 4 to 7: settles every establishment's sales and purchases in
        /// four passes, so that the money buyers pay is exactly the money sellers receive:
        /// <list type="number">
        /// <item>Sellers: units sold (all of the offer if the market is short, else a share);
        /// <c>Scratch.Offer</c> is overwritten with it.</item>
        /// <item>Buyers: the contracted part (served first) and the spot part of each order,
        /// paid at the contract price and the market price.</item>
        /// <item>The stand-in pays the market price for what it took (STOPGAP(SG-012): from nowhere).</item>
        /// <item>Sellers are paid the market's takings, shared by the value of their sales at
        /// their own price (their asking price for markup goods, else the market price).</item>
        /// </list>
        /// </summary>
        private static void SellerQuantities(SimState state)
        {
            var data = state.Data;
            var est = state.Establishments;
            var markets = state.Markets;
            var scratch = state.Scratch;
            int lines = data.Lines.Count;
            int housing = HousingProduct(data.Products);
            for (int row = 0; row < est.LineRowCount; row++)
            {
                Fixed offer = scratch.Offer[row];
                if (offer == Fixed.Zero)
                    continue;
                int s = row / lines;
                int product = data.Lines.Output[row - s * lines];
                int m = OutputMarket(state, s, product);
                Fixed supply = RestSupply(state, m), demand = RestDemand(state, m);
                if (IsNetworkMarket(state, m))
                    demand = scratch.NetworkTaken[m]; // shared out already; sellers share what was taken
                // Under its nation's binding cap, the seller first serves its own nation's
                // sub-market (its share of what that serves); the rest of its offer joins the region.
                Fixed domestic = Fixed.Zero;
                int g = CappedGroup(state, state.States.Owner[s], m);
                if (g >= 0)
                {
                    scratch.CapOfferedSoFar[g] += offer;
                    Fixed upToDomestic = Fixed.MulDiv(scratch.CapOfferedSoFar[g], scratch.CapServed[g], scratch.CapSupply[g]);
                    domestic = upToDomestic - scratch.CapSoldSoFar[g];
                    scratch.CapSoldSoFar[g] = upToDomestic;
                    scratch.CapDomestic[row] = domestic;
                }
                Fixed restOffer = offer - domestic;
                Fixed sold;
                if (supply <= demand)
                {
                    sold = restOffer;
                }
                else
                {
                    scratch.OfferedSoFar[m] += restOffer;
                    Fixed upTo = Fixed.MulDiv(scratch.OfferedSoFar[m], demand, supply);
                    sold = upTo - scratch.SoldSoFar[m];
                    scratch.SoldSoFar[m] = upTo;
                }
                // The regional pool is shared by the value of regional sales; domestic sales are paid from their own pool.
                scratch.SellerValue[m] += Fixed.MulDiv(sold, SellerPrice(state, row, product, m), data.Products.Batch[product]);
                sold += domestic;
                // Housing and networks can't be stored: what isn't sold today is lost.
                est.OutputStock[row] = product == housing || data.Products.Kind[product] == ProductKind.Network
                    ? Fixed.Zero
                    : est.OutputStock[row] - sold;
                scratch.Offer[row] = sold;
                scratch.MarketSold[m] += sold;
                if (scratch.FloorsActive != 0)
                    SupportBuy(state, row, s, product, m, offer - sold);
            }
        }

        private static void BuyerPurchases(SimState state)
        {
            var data = state.Data;
            var est = state.Establishments;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var slots = data.StockSlots;
            int buildings = data.Buildings.Count;
            int products = data.Products.Count;
            var networks = data.Networks;
            var rates = state.Nations.SubsidyRate;
            var cost = state.Nations.PolicyCost;
            Array.Clear(cost, 0, cost.Length); // today's policy costs start here (settlement's first payments); STOPGAP(SG-022): charged to the budget in full at once
            // Idle establishments order nothing: only the active ones buy.
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int s = e / buildings, b = e - s * buildings;
                int marketBase = state.States.Region[s] * products;
                int nation = state.States.Owner[s];
                Fixed paid = Fixed.Zero;
                int slotStart = s * slots.TotalSlots + slots.BuildingStart[b];
                int groupBase = -1;
                bool priority = false;
                for (int k = 0; k < slots.BuildingCount[b]; k++)
                {
                    int stockRow = slotStart + k;
                    Fixed order = scratch.Order[stockRow];
                    if (order == Fixed.Zero)
                        continue;
                    int product = slots.SlotProduct[slots.BuildingStart[b] + k];
                    int m = marketBase + product;
                    Fixed contractOrder = Contracts.ContractPart(data.Products, product, order);
                    Fixed spotOrder = order - contractOrder;
                    Fixed contractBought, spotBought;
                    Fixed batch = data.Products.Batch[product];
                    Fixed payment;
                    int capGroup = CappedGroup(state, nation, m);
                    if (capGroup >= 0)
                    {
                        // Its nation's cap binds: served in the nation's sub-market, at the cap
                        // (contracts at the lower of their price and the cap).
                        if (groupBase < 0)
                            groupBase = BuyerGroupBase(state, s, b, out priority);
                        int g = capGroup;
                        contractBought = ShareOut(contractOrder, scratch.CapContract[g], scratch.CapContractGrant[g],
                            ref scratch.CapContractOrderedSoFar[g], ref scratch.CapContractBoughtSoFar[g]);
                        spotBought = priority
                            ? ShareOut(spotOrder, scratch.PriorityDemand[g], scratch.PriorityGrant[g], ref scratch.PriorityOrderedSoFar[g], ref scratch.PriorityBoughtSoFar[g])
                            : ShareOut(spotOrder, scratch.OtherDemand[g], scratch.OtherGrant[g], ref scratch.OtherOrderedSoFar[g], ref scratch.OtherBoughtSoFar[g]);
                        Fixed cap = BindingCap(state, nation, m);
                        payment = Fixed.MulDiv(contractBought, Fixed.Min(est.ContractPrice[stockRow], cap), batch)
                                  + Fixed.MulDiv(spotBought, cap, batch);
                        scratch.CapPaid[g] += payment;
                    }
                    else
                    {
                        Fixed supply = RestSupply(state, m);
                        if (RestDemand(state, m) <= supply)
                        {
                            contractBought = contractOrder;
                            spotBought = spotOrder;
                        }
                        else
                        {
                            // Short: contracts first, one ratio for all of them; then this
                            // buyer's share of its group's spot grant.
                            Fixed contractDemand = RestContract(state, m);
                            contractBought = ShareOut(contractOrder, contractDemand, Fixed.Min(contractDemand, supply),
                                ref scratch.OrderedSoFar[m], ref scratch.BoughtSoFar[m]);
                            if (groupBase < 0)
                                groupBase = BuyerGroupBase(state, s, b, out priority);
                            int g = groupBase + product;
                            spotBought = priority
                                ? ShareOut(spotOrder, scratch.PriorityDemand[g], scratch.PriorityGrant[g], ref scratch.PriorityOrderedSoFar[g], ref scratch.PriorityBoughtSoFar[g])
                                : ShareOut(spotOrder, scratch.OtherDemand[g], scratch.OtherGrant[g], ref scratch.OtherOrderedSoFar[g], ref scratch.OtherBoughtSoFar[g]);
                        }
                        payment = Fixed.MulDiv(contractBought, est.ContractPrice[stockRow], batch)
                                  + Fixed.MulDiv(spotBought, markets.Price[m], batch);
                        scratch.BuyerPaid[m] += payment;
                    }
                    est.InputStock[stockRow] += contractBought + spotBought;
                    scratch.MarketBought[m] += contractBought + spotBought;
                    paid += payment - FirmSubsidy(rates, cost, nation, product, products, payment);
                }
                // Networks: what it drew today, within its grant.
                for (int n = 0; n < networks.Count; n++)
                {
                    Fixed order = scratch.NetworkOrder[e * networks.Count + n];
                    if (order == Fixed.Zero)
                        continue;
                    int product = networks.Product[n];
                    int m = marketBase + product;
                    Fixed bought = order; // what it drew, within its grant (AllocateNetworks)
                    int capGroup = CappedGroup(state, nation, m);
                    Fixed payment = Fixed.MulDiv(bought, capGroup >= 0 ? BindingCap(state, nation, m) : markets.Price[m], data.Products.Batch[product]);
                    scratch.MarketBought[m] += bought;
                    if (capGroup >= 0)
                        scratch.CapPaid[capGroup] += payment; // under its electricity cap, at the cap, into its sub-market's pool
                    else
                        scratch.BuyerPaid[m] += payment;
                    paid += payment - FirmSubsidy(rates, cost, nation, product, products, payment);
                }
                if (paid != Fixed.Zero)
                    Production.PayOwners(state, e, -paid);
            }
        }

        /// <summary>
        /// The state's part of a firm's payment under the nation's consumer subsidy for firms
        /// (classes 0 and 1): recorded as a policy cost, and taken off what the buyer pays.
        /// Sellers still get the whole payment.
        /// </summary>
        private static Fixed FirmSubsidy(Fixed[] rates, Fixed[] cost, int nation, int product, int products, Fixed payment)
        {
            int i = NationStore.SubsidyIndex(nation, product, products, SubsidyKind.ConsumerFirms);
            if (rates[i] == Fixed.Zero)
                return Fixed.Zero;
            Fixed subsidy = payment * rates[i];
            cost[i] += subsidy;
            return subsidy;
        }

        /// <summary>
        /// The stand-in pays the market price for what it took (capped nations' slices their
        /// cap). Of each payment, the households' part (their share of the stand-in's demand, 3.3a)
        /// is recorded for their purses (<c>Scratch.HouseholdPaid</c>, or per pair where the
        /// stand-in is split into slices); a pops subsidy's part is the state's (recorded in
        /// <c>Nations.PolicyCost</c>, charged to the budget); the rest comes from nowhere
        /// (STOPGAP(SG-012)), counted in <c>Scratch.MoneyFromNowhere</c>.
        /// </summary>
        private static void StandInPayments(SimState state)
        {
            var markets = state.Markets;
            var scratch = state.Scratch;
            var products = state.Data.Products;
            if (scratch.SlicesActive != 0)
            {
                int last = state.Regions.Count - 1;
                Array.Clear(scratch.HouseholdPairPaid, 0, (scratch.RegionPairStart[last] + scratch.RegionPairCount[last]) * products.Count);
            }
            Fixed fromNowhere = Fixed.Zero;
            for (int m = 0; m < markets.Count; m++)
            {
                scratch.HouseholdByPair[m] = 0;
                scratch.HouseholdPaid[m] = Fixed.Zero;
                Fixed taken = scratch.MarketSold[m] - scratch.MarketBought[m];
                if (taken <= Fixed.Zero)
                    continue;
                Fixed batch = products.Batch[MarketProduct(state, m)];
                if (IsCapped(state, m))
                    taken -= CappedStandInPayments(state, m, batch, ref fromNowhere); // capped nations' slices, at their caps
                Fixed value = Fixed.MulDiv(taken, markets.Price[m], batch);
                scratch.BuyerPaid[m] += value;
                if (HasSlices(state, m))
                {
                    scratch.HouseholdByPair[m] = 1;
                    fromNowhere += PaySlices(state, m, value);
                }
                else
                {
                    Fixed households = HouseholdQuantity(state, m, scratch.HouseholdMoney[m], markets.Price[m]);
                    Fixed paid = households == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(value, households, StandInDemand(state, m));
                    scratch.HouseholdPaid[m] = paid;
                    fromNowhere += value - paid;
                }
            }
            scratch.MoneyFromNowhere[0] += fromNowhere;
        }

        /// <summary>
        /// The capped nations' slices of the stand-in pay their cap for their grants, into their
        /// sub-markets' pools, split between the households, the pops subsidy and nowhere as in
        /// <see cref="StandInPayments"/>. Returns the quantity they took.
        /// </summary>
        private static Fixed CappedStandInPayments(SimState state, int market, Fixed batch, ref Fixed fromNowhere)
        {
            var scratch = state.Scratch;
            int products = state.Data.Products.Count;
            int region = market / products, product = market - region * products;
            Fixed took = Fixed.Zero;
            int pairEnd = scratch.RegionPairStart[region] + scratch.RegionPairCount[region];
            for (int pair = scratch.RegionPairStart[region]; pair < pairEnd; pair++)
            {
                int nation = scratch.PairNation[pair];
                Fixed cap = BindingCap(state, nation, market);
                if (cap == Fixed.Zero)
                    continue;
                int g = pair * products + product;
                Fixed value = Fixed.MulDiv(scratch.CapPopsGrant[g], cap, batch);
                scratch.CapPaid[g] += value;
                took += scratch.CapPopsGrant[g];
                int i = NationStore.SubsidyIndex(nation, product, products, SubsidyKind.ConsumerPops);
                Fixed rate = state.Nations.SubsidyRate[i];
                Fixed subsidy = rate == Fixed.Zero ? Fixed.Zero : value * rate;
                state.Nations.PolicyCost[i] += subsidy;
                Fixed households = Fixed.Zero;
                if (scratch.CapPops[g] != Fixed.Zero && scratch.RegionPopulation[region] != Fixed.Zero)
                {
                    StandInSlice(state, market, pair, out _, out Fixed householdQty);
                    if (householdQty != Fixed.Zero)
                        households = Fixed.MulDiv(value - subsidy, householdQty, scratch.CapPops[g]);
                }
                scratch.HouseholdPairPaid[g] += households;
                fromNowhere += value - subsidy - households;
            }
            return took;
        }

        /// <summary>
        /// What the stand-in paid in the regional market, by the slices of the nations without a
        /// binding cap (theirs are paid in their sub-markets, <see cref="CappedStandInPayments"/>):
        /// each slice's share of <paramref name="value"/>; of that, its pops subsidy's rate is the
        /// state's (recorded in <c>Nations.PolicyCost</c>) and the households' part of the rest is
        /// recorded for their purses. Returns what came from nowhere (STOPGAP(SG-012)).
        /// </summary>
        private static Fixed PaySlices(SimState state, int market, Fixed value)
        {
            var scratch = state.Scratch;
            int products = state.Data.Products.Count;
            int region = market / products, product = market - region * products;
            int pairStart = scratch.RegionPairStart[region], pairEnd = pairStart + scratch.RegionPairCount[region];
            Fixed total = Fixed.Zero;
            for (int pair = pairStart; pair < pairEnd; pair++)
                if (BindingCap(state, scratch.PairNation[pair], market) == Fixed.Zero)
                    total += StandInSlice(state, market, pair, out _);
            if (total == Fixed.Zero)
                return value;
            Fixed paid = Fixed.Zero;
            for (int pair = pairStart; pair < pairEnd; pair++)
            {
                if (BindingCap(state, scratch.PairNation[pair], market) != Fixed.Zero)
                    continue;
                Fixed slice = StandInSlice(state, market, pair, out Fixed rate, out Fixed householdQty);
                if (slice == Fixed.Zero)
                    continue;
                Fixed share = Fixed.MulDiv(value, slice, total);
                Fixed subsidy = Fixed.Zero;
                if (rate != Fixed.Zero)
                {
                    subsidy = share * rate;
                    state.Nations.PolicyCost[NationStore.SubsidyIndex(scratch.PairNation[pair], product, products, SubsidyKind.ConsumerPops)] += subsidy;
                }
                Fixed households = householdQty == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(share - subsidy, householdQty, slice);
                scratch.HouseholdPairPaid[pair * products + product] += households;
                paid += subsidy + households;
            }
            return value - paid;
        }

        private static void SellerPayments(SimState state)
        {
            MoveImportPayments(state);
            var data = state.Data;
            var est = state.Establishments;
            var scratch = state.Scratch;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            int products = data.Products.Count;
            var rates = state.Nations.SubsidyRate;
            var cost = state.Nations.PolicyCost;
            for (int s = 0; s < state.States.Count; s++)
            {
                int nation = state.States.Owner[s];
                for (int b = 0; b < buildings; b++)
                {
                    Fixed received = Fixed.Zero;
                    int lineEnd = data.Buildings.LineStart[b] + data.Buildings.LineCount[b];
                    for (int l = data.Buildings.LineStart[b]; l < lineEnd; l++)
                    {
                        int row = s * lines + l;
                        Fixed sold = scratch.Offer[row];
                        bool floors = scratch.FloorsActive != 0;
                        if (sold == Fixed.Zero && (!floors || scratch.FloorBought[row] == Fixed.Zero))
                            continue;
                        Fixed soldAll = sold;
                        int product = data.Lines.Output[l];
                        int m = OutputMarket(state, s, product);
                        Fixed takings = Fixed.Zero;
                        int g = CappedGroup(state, nation, m);
                        if (g >= 0 && scratch.CapServed[g] != Fixed.Zero)
                        {
                            // Domestic sales under the cap: a share of the sub-market's pool by quantity.
                            Fixed domestic = scratch.CapDomestic[row];
                            sold -= domestic;
                            scratch.CapQtySoFar[g] += domestic;
                            Fixed upToDomestic = Fixed.MulDiv(scratch.CapQtySoFar[g], scratch.CapPaid[g], scratch.CapServed[g]);
                            takings += upToDomestic - scratch.CapPaidSoFar[g];
                            scratch.CapPaidSoFar[g] = upToDomestic;
                        }
                        scratch.ValueSoFar[m] += Fixed.MulDiv(sold, SellerPrice(state, row, product, m), data.Products.Batch[product]);
                        Fixed upTo = scratch.SellerValue[m] == Fixed.Zero
                            ? Fixed.Zero
                            : Fixed.MulDiv(scratch.ValueSoFar[m], scratch.BuyerPaid[m], scratch.SellerValue[m]);
                        takings += upTo - scratch.PaidSoFar[m];
                        scratch.PaidSoFar[m] = upTo;
                        received += takings;
                        // Producer subsidy: a share of the takings on top, from the state (charged to its budget by NationBudgets; STOPGAP(SG-022): in full at once).
                        int i = NationStore.SubsidyIndex(nation, product, products, SubsidyKind.Producer);
                        if (rates[i] != Fixed.Zero)
                        {
                            Fixed subsidy = takings * rates[i];
                            cost[i] += subsidy;
                            received += subsidy;
                        }
                        if (floors)
                            received += FloorPayment(state, row, nation, product, m, soldAll, takings);
                    }
                    if (received != Fixed.Zero)
                        Production.PayOwners(state, s * buildings + b, received);
                }
            }
        }

        /// <summary>
        /// One buyer's part of a group's grant: the cumulative orders so far × grant ÷ group
        /// demand, less what earlier buyers got, so the group's purchases add up to its grant.
        /// A group granted all it asked for gets every order in full (the same result: x × d ÷ d
        /// is exactly x) without the division; its counters are then left untouched, since
        /// every buyer in the group takes this path.
        /// </summary>
        private static Fixed ShareOut(Fixed order, Fixed groupDemand, Fixed grant, ref Fixed orderedSoFar, ref Fixed boughtSoFar)
        {
            if (grant == groupDemand)
                return order;
            orderedSoFar += order;
            Fixed upTo = Fixed.MulDiv(orderedSoFar, grant, groupDemand);
            Fixed bought = upTo - boughtSoFar;
            boughtSoFar = upTo;
            return bought;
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
                worldDemand[p] += PriceDemand(state, m);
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
                    markets.Basis[m] = BasisRule(markets.Basis[m], markets.WorldPrice[p], markets.Supply[m], PriceDemand(state, m));
                    markets.Price[m] = Fixed.Clamp(markets.WorldPrice[p] + markets.Basis[m],
                        reference * MinPriceFactor, reference * MaxPriceFactor);
                }
                else if (products.Pricing[p] != PricingRegime.Markup)
                {
                    // Housing (rent) and the networks. Markup goods' prices come from their sellers' asks.
                    markets.Price[m] = GapRule(markets.Price[m], reference, products.DailyRate[p],
                        markets.Supply[m], PriceDemand(state, m));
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
        /// <see cref="CollectDemand"/> clears again for settlement.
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
