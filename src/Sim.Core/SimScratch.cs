using Sim.Core.Stores;

namespace Sim.Core
{
    /// <summary>
    /// Work buffers that systems share within one tick, allocated once with the state so the
    /// tick allocates nothing. Not state: not hashed, saved or loaded. A buffer is always
    /// written before it is read in the same tick, so nothing carries from one tick to the next
    /// (which is what keeps it out of the save without breaking determinism).
    /// </summary>
    public sealed class SimScratch
    {
        /// <summary>
        /// Quantity each line row offers today. Written by Production, read by Markets, which
        /// overwrites it with the quantity sold during settlement.
        /// </summary>
        public readonly Fixed[] Offer;
        /// <summary>
        /// What each establishment asks of each network today: [establishment × network count +
        /// network]. Written by Production, read by Markets.
        /// </summary>
        public readonly Fixed[] NetworkOrder;
        /// <summary>Quantity each input stock row orders today. Written by Production, read by Markets.</summary>
        public readonly Fixed[] Order;
        /// <summary>
        /// Production's first pass, for its second: a full day's use per input stock row (recipe
        /// inputs; upkeep and robots), carried output stock per line row, and each
        /// establishment's input-limited share.
        /// </summary>
        public readonly Fixed[] Need, Upkeep, Carried, InputShare;
        /// <summary>
        /// Production's first pass, for everyone after it that day: each establishment's
        /// utilisation (-1 if idle, <c>Production.Utilisation</c>), and the establishments that
        /// aren't idle, in ascending id, the first <see cref="ActiveCount"/> entries of
        /// <see cref="Active"/>. Idle establishments offer and order nothing, so loops over
        /// orders can walk this list instead of every establishment (about half are idle).
        /// </summary>
        public readonly Fixed[] Utilisation;
        public readonly int[] Active;
        public int ActiveCount;
        /// <summary>
        /// What each establishment was granted of each network today, as <see cref="NetworkOrder"/>.
        /// Written by <c>Markets.AllocateNetworks</c>, read by Production.
        /// </summary>
        public readonly Fixed[] NetworkGrant;
        /// <summary>
        /// Per market, networks only: the network producers' own orders (served first), and what
        /// the stand-in buyer was granted. Written by <c>Markets.AllocateNetworks</c>.
        /// </summary>
        public readonly Fixed[] ProducerDemand, StandInGrant;
        /// <summary>Per network market: what buyers and the stand-in actually took today. Written and read by Markets.</summary>
        public readonly Fixed[] NetworkTaken;
        /// <summary>
        /// Services: lots each establishment wants of each category today, [establishment ×
        /// category count + category]; and per line row, lots delivered and lots × automation
        /// (for quality). Written by Production, read by Services.
        /// </summary>
        public readonly Fixed[] ServiceOrder, ServiceOutput, ServiceAutomation;
        /// <summary>
        /// Per product, today's units made into output stock, used from input stock and written
        /// off above the output stock cap. Written by Production; read only by the M2 exit check's
        /// conservation test, so every unit can be accounted for. Counted only while
        /// <see cref="CountUnits"/> is set (by that test), so they cost nothing otherwise.
        /// </summary>
        public readonly Fixed[] UnitsMade, UnitsUsed, UnitsWrittenOff;
        /// <summary>Set by tests to fill <see cref="UnitsMade"/>, <see cref="UnitsUsed"/> and <see cref="UnitsWrittenOff"/>. Never set by the sim.</summary>
        public bool CountUnits;
        /// <summary>
        /// Per service pool (a state's category, or for digital categories a region's:
        /// <c>Services.Pool</c>): capacity, demand, money paid, automation-weighted capacity, and
        /// the running totals of the sellers' share-out. Written and read by Services.
        /// </summary>
        public readonly Fixed[] PoolCapacity, PoolDemand, PoolPaid, PoolAutomation, PoolOutputSoFar, PoolPaidSoFar;
        /// <summary>Per service pool: the public part of today's demand (SPEC-039), served after the paying buyers. Written by <c>Systems.Services</c>.</summary>
        public readonly Fixed[] PoolPublicDemand;
        /// <summary>Per service pool: providers' staff employed and the people living in its area (a state, or a region for digital categories), for quality's staff term (SPEC-028).</summary>
        public readonly Fixed[] PoolStaff, PoolPopulation;
        /// <summary>Per market: offers and orders seen so far in the share-out, and what they got.</summary>
        public readonly Fixed[] OfferedSoFar, SoldSoFar, OrderedSoFar, BoughtSoFar;
        /// <summary>
        /// Per market, for settlement: units sold and bought by establishments, the value of
        /// sales at sellers' own prices, the money buyers paid (the stand-in included), and the
        /// running totals of the sellers' share-out of that money.
        /// </summary>
        public readonly Fixed[] MarketSold, MarketBought, SellerValue, BuyerPaid, ValueSoFar, PaidSoFar;

        /// <summary>
        /// Nations present in each region, as (region, nation) <b>pairs</b> numbered region by
        /// region in ascending nation order, rebuilt daily by <c>Systems.Markets</c> from the
        /// states' owners: [region × nations + nation] → pair, or -1.
        /// </summary>
        public readonly int[] PairOf;
        /// <summary>Each region's first pair and number of pairs.</summary>
        public readonly int[] RegionPairStart, RegionPairCount;
        /// <summary>The nation of each pair.</summary>
        public readonly int[] PairNation;
        /// <summary>
        /// 1 if any nation has a consumer subsidy for pops or a price cap today, else 0, set with
        /// the pairs. Only then are <see cref="PairPopulation"/> and <see cref="RegionPopulation"/>
        /// counted, and the stand-in buyer split into nations' slices where needed (SPEC-024).
        /// </summary>
        public int SlicesActive;
        /// <summary>1 if any nation has a price cap, else 0, set with the pairs (<c>Systems.Markets</c>, caps).</summary>
        public int CapsActive;
        /// <summary>1 if any nation has a price floor, a stockpile or a floor cost to clear, else 0, set with the pairs (<c>Systems.Markets</c>, floors).</summary>
        public int FloorsActive;
        /// <summary>
        /// Per market: concentration (HHI, 0–1) of markup goods' regional markets, by capacity
        /// share, each domestic sector corporation counted as its building's equivalent firms
        /// (SPEC-019). Written daily by <c>Systems.Pricing.MeasureConcentration</c> before pricing.
        /// </summary>
        public readonly Fixed[] MarketHhi;
        /// <summary>Per [(region × nation count + nation) × line count + line]: that corporation's capacity (line capital) in the region, for <see cref="MarketHhi"/>.</summary>
        public readonly Fixed[] ConcentrationCapacity;
        /// <summary>Per market, while <see cref="FloorsActive"/>: today's support buying, which the price rule counts as state demand.</summary>
        public readonly Fixed[] FloorSupport;
        /// <summary>Per line row, while <see cref="FloorsActive"/>: what the state bought from it today at the floor.</summary>
        public readonly Fixed[] FloorBought;
        /// <summary>Per market, while <see cref="CapsActive"/>: 1 if some nation's cap binds there today.</summary>
        public readonly int[] CappedMarket;
        /// <summary>
        /// Per market with a binding cap: the rest of the region's supply, demand and contract
        /// demand (capped nations' sub-markets taken out, their surplus left in), and the capped
        /// nations' unserved demand.
        /// </summary>
        public readonly Fixed[] RestSupply, RestDemand, RestContract, CapUnmet;
        /// <summary>
        /// Per buyer group [pair × product] of a binding cap's sub-market: the nation's sellers'
        /// supply; its contract and pops demand and their grants; what it serves; the contract
        /// share-out counters; the sellers' share-out of quantity; the money its buyers paid; and
        /// the sellers' share-out of that money.
        /// </summary>
        public readonly Fixed[] CapSupply, CapContract, CapContractGrant, CapPops, CapPopsGrant, CapServed,
            CapContractOrderedSoFar, CapContractBoughtSoFar, CapOfferedSoFar, CapSoldSoFar, CapPaid, CapQtySoFar, CapPaidSoFar;
        /// <summary>
        /// Per buyer group of a binding cap's sub-market (SPEC-026): the imports it asks the rest
        /// of the region for while the price is within the fade band above the cap, and the
        /// imports granted, paid at the cap.
        /// </summary>
        public readonly Fixed[] CapImportDemand, CapImported;
        /// <summary>Per buyer group of a binding electricity cap: what the nation's establishments actually drew today (they may draw less than their grant).</summary>
        public readonly Fixed[] CapTaken;
        /// <summary>Per line row selling into a binding cap's sub-market: the part of today's sales made there, at the cap.</summary>
        public readonly Fixed[] CapDomestic;
        /// <summary>People in each pair's states, and in each region; counted only while <see cref="PopsSubsidyActive"/>.</summary>
        public readonly Fixed[] PairPopulation, RegionPopulation;
        /// <summary>
        /// Per buyer group, [pair × product count + product]: establishments' spot demand split
        /// into the nation's priority-list buyers and the rest; what the allocation grants each;
        /// and the running totals of the cumulative share-out within each.
        /// </summary>
        public readonly Fixed[] PriorityDemand, OtherDemand, PriorityGrant, OtherGrant,
            PriorityOrderedSoFar, PriorityBoughtSoFar, OtherOrderedSoFar, OtherBoughtSoFar;

        /// <summary>
        /// Wages paid today by each state's establishments, by occupation: [state × occupation].
        /// Written by Production, paid to pops by Incomes.
        /// </summary>
        public readonly Fixed[] WagesPaid;
        /// <summary>Each corporation's cash before today's production, for its day's profit. Written by Production.</summary>
        public readonly Fixed[] CashAtDayStart;
        /// <summary>Profit paid out today to each nation's capitalist pops (D5). Written and read by Incomes.</summary>
        public readonly Fixed[] Payout;
        /// <summary>People in each nation's capitalist pops today, and a running total for the share-out. Incomes.</summary>
        public readonly Fixed[] Capitalists, CapitalistsSoFar, PayoutSoFar;

        /// <summary>
        /// Today's flows through each nation's budget, money units by nation: payroll and income
        /// tax collected and benefits and pensions paid (by Incomes), the public share of services
        /// (by Services). <c>Systems.NationBudgets</c> applies them to <c>Nations.Budget</c>.
        /// </summary>
        public readonly Fixed[] PayrollTaxPaid, IncomeTaxPaid, BenefitsPaid, PensionsPaid, PublicServicesPaid;
        /// <summary>
        /// Money that entered the economy from nowhere today, one element: what the stand-in
        /// buyer paid (SG-012) in goods markets, capped sub-markets and services, less the public
        /// share of services the budget paid. Cleared by Production, added to by Markets and
        /// Services; the money invariant test checks every other flow moves between accounts.
        /// </summary>
        public readonly Fixed[] MoneyFromNowhere;
        /// <summary>
        /// The household purses' money a day in each market (goods, housing, networks), summed over
        /// the market's states from <c>States.HouseholdDemand</c>; and the same per (region,
        /// nation) pair and product where the stand-in is split into slices. Built with the pairs by
        /// Markets (twice a day: networks, then goods), read where the stand-in's demand is.
        /// </summary>
        public readonly Fixed[] HouseholdMoney, HouseholdPairMoney;
        /// <summary>
        /// What the households paid today, per market, or per pair and product where the market's
        /// stand-in was paid by slices (<see cref="HouseholdByPair"/> = 1). Written by Markets'
        /// stand-in payments, shared out to the states' purses by <c>Systems.Spending</c>.
        /// </summary>
        public readonly Fixed[] HouseholdPaid, HouseholdPairPaid;
        public readonly int[] HouseholdByPair;
        /// <summary>Running totals of the purses' share-out (Spending), per market and per pair and product.</summary>
        public readonly Fixed[] HouseholdMoneySoFar, HouseholdPaidSoFar, HouseholdPairMoneySoFar, HouseholdPairPaidSoFar;

        public SimScratch(SimState state)
        {
            MoneyFromNowhere = new Fixed[1];
            PayrollTaxPaid = new Fixed[state.NationCount];
            IncomeTaxPaid = new Fixed[state.NationCount];
            BenefitsPaid = new Fixed[state.NationCount];
            PensionsPaid = new Fixed[state.NationCount];
            PublicServicesPaid = new Fixed[state.NationCount];
            WagesPaid = new Fixed[state.States.Count * Data.DataCounts.Occupations];
            CashAtDayStart = new Fixed[state.Corporations.Count];
            Payout = new Fixed[state.NationCount];
            Capitalists = new Fixed[state.NationCount];
            CapitalistsSoFar = new Fixed[state.NationCount];
            PayoutSoFar = new Fixed[state.NationCount];
            var establishments = state.Establishments;
            var markets = state.Markets;
            Offer = new Fixed[establishments.LineRowCount];
            Order = new Fixed[establishments.StockRowCount];
            NetworkOrder = new Fixed[establishments.Count * state.Data.Networks.Count];
            NetworkGrant = new Fixed[establishments.Count * state.Data.Networks.Count];
            Need = new Fixed[establishments.StockRowCount];
            Upkeep = new Fixed[establishments.StockRowCount];
            Carried = new Fixed[establishments.LineRowCount];
            InputShare = new Fixed[establishments.Count];
            Utilisation = new Fixed[establishments.Count];
            Active = new int[establishments.Count];
            ProducerDemand = new Fixed[markets.Count];
            StandInGrant = new Fixed[markets.Count];
            NetworkTaken = new Fixed[markets.Count];
            int categories = state.Data.ServiceCount;
            ServiceOrder = new Fixed[establishments.Count * categories];
            ServiceOutput = new Fixed[establishments.LineRowCount];
            ServiceAutomation = new Fixed[establishments.LineRowCount];
            UnitsMade = new Fixed[state.Data.Products.Count];
            UnitsUsed = new Fixed[state.Data.Products.Count];
            UnitsWrittenOff = new Fixed[state.Data.Products.Count];
            int pools = (state.States.Count + state.Regions.Count) * categories;
            PoolCapacity = new Fixed[pools];
            PoolDemand = new Fixed[pools];
            PoolPublicDemand = new Fixed[pools];
            PoolPaid = new Fixed[pools];
            PoolAutomation = new Fixed[pools];
            PoolStaff = new Fixed[pools];
            PoolPopulation = new Fixed[pools];
            PoolOutputSoFar = new Fixed[pools];
            PoolPaidSoFar = new Fixed[pools];
            OfferedSoFar = new Fixed[markets.Count];
            SoldSoFar = new Fixed[markets.Count];
            OrderedSoFar = new Fixed[markets.Count];
            BoughtSoFar = new Fixed[markets.Count];
            MarketSold = new Fixed[markets.Count];
            MarketBought = new Fixed[markets.Count];
            SellerValue = new Fixed[markets.Count];
            BuyerPaid = new Fixed[markets.Count];
            ValueSoFar = new Fixed[markets.Count];
            PaidSoFar = new Fixed[markets.Count];

            // At most one pair per state.
            int pairs = state.States.Count;
            PairOf = new int[state.Regions.Count * state.NationCount];
            RegionPairStart = new int[state.Regions.Count];
            RegionPairCount = new int[state.Regions.Count];
            PairNation = new int[pairs];
            PairPopulation = new Fixed[pairs];
            RegionPopulation = new Fixed[state.Regions.Count];
            int groups = pairs * state.Data.Products.Count;
            HouseholdMoney = new Fixed[markets.Count];
            HouseholdPaid = new Fixed[markets.Count];
            HouseholdByPair = new int[markets.Count];
            HouseholdMoneySoFar = new Fixed[markets.Count];
            HouseholdPaidSoFar = new Fixed[markets.Count];
            HouseholdPairMoney = new Fixed[groups];
            HouseholdPairPaid = new Fixed[groups];
            HouseholdPairMoneySoFar = new Fixed[groups];
            HouseholdPairPaidSoFar = new Fixed[groups];
            CappedMarket = new int[markets.Count];
            RestSupply = new Fixed[markets.Count];
            RestDemand = new Fixed[markets.Count];
            RestContract = new Fixed[markets.Count];
            CapUnmet = new Fixed[markets.Count];
            FloorSupport = new Fixed[markets.Count];
            MarketHhi = new Fixed[markets.Count];
            ConcentrationCapacity = new Fixed[state.Regions.Count * state.NationCount * state.Data.Lines.Count];
            FloorBought = new Fixed[establishments.LineRowCount];
            CapSupply = new Fixed[groups];
            CapContract = new Fixed[groups];
            CapContractGrant = new Fixed[groups];
            CapPops = new Fixed[groups];
            CapPopsGrant = new Fixed[groups];
            CapServed = new Fixed[groups];
            CapContractOrderedSoFar = new Fixed[groups];
            CapContractBoughtSoFar = new Fixed[groups];
            CapOfferedSoFar = new Fixed[groups];
            CapSoldSoFar = new Fixed[groups];
            CapPaid = new Fixed[groups];
            CapQtySoFar = new Fixed[groups];
            CapPaidSoFar = new Fixed[groups];
            CapImportDemand = new Fixed[groups];
            CapImported = new Fixed[groups];
            CapTaken = new Fixed[groups];
            CapDomestic = new Fixed[establishments.LineRowCount];
            PriorityDemand = new Fixed[groups];
            OtherDemand = new Fixed[groups];
            PriorityGrant = new Fixed[groups];
            OtherGrant = new Fixed[groups];
            PriorityOrderedSoFar = new Fixed[groups];
            PriorityBoughtSoFar = new Fixed[groups];
            OtherOrderedSoFar = new Fixed[groups];
            OtherBoughtSoFar = new Fixed[groups];
        }
    }
}
