using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>Market clearing, settlement and the gap rule (Phase 1 spec 9.2, 9.4), with hand-set offers and orders.</summary>
public class MarketsTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Line(string id) => Array.IndexOf(Data.Lines.Id, id);
    private static Fixed F(string text) => Sim.Scenario.FixedParser.TryParse(text, out var v, out _) ? v : throw new FormatException(text);

    // ---- The gap rule ----

    private static readonly Fixed Ref = Fixed.FromInt(30); // grain: 0.3 a t × batch 100
    private static readonly Fixed K = F("0.02");

    [Fact]
    public void GapRule_InsideTheDeadBand_DoesNotMove()
    {
        Assert.Equal(Ref, Markets.GapRule(Ref, Ref, K, F("1000"), F("1009")));  // g = 0.9%
        Assert.Equal(Ref, Markets.GapRule(Ref, Ref, K, F("1009"), F("1000")));
        Assert.Equal(Ref, Markets.GapRule(Ref, Ref, K, Fixed.Zero, Fixed.Zero));
    }

    [Fact]
    public void GapRule_MovesByKTimesTheGap()
    {
        // Demand 25% over supply: g = 0.2, P × (1 + 0.02 × 0.2) = 30.12.
        Assert.Equal(F("30.12"), Markets.GapRule(Ref, Ref, K, F("800"), F("1000")));
        // Supply twice demand: g = -0.5, 30 × (1 - 0.01) = 29.7.
        Assert.Equal(F("29.7"), Markets.GapRule(Ref, Ref, K, F("2000"), F("1000")));
    }

    [Fact]
    public void GapRule_SmallHousingMoves_AreNotTruncatedAway()
    {
        // Housing k = 0.25% at a 2% gap: a 0.005% move, which a k × g computed alone at 4
        // decimals would round to nothing (the plan's precision note).
        Fixed price = Fixed.FromInt(10_000);
        Fixed next = Markets.GapRule(price, price, F("0.0025"), F("980"), F("1000"));
        Assert.Equal(F("10000.5"), next);
    }

    [Fact]
    public void GapRule_StaysWithinPoint2To5TimesReference()
    {
        Assert.Equal(Ref * 5, Markets.GapRule(Ref * 5, Ref, F("0.05"), Fixed.One, Fixed.FromInt(10)));
        Assert.Equal(Ref / 5, Markets.GapRule(Ref / 5, Ref, F("0.05"), Fixed.FromInt(10), Fixed.One));
    }

    [Fact]
    public void DailySteps_EveryNamedStepRuns_AndNoMore()
    {
        // Daily and Bench both walk DailyStepNames, so a step added to DailyStep must be named.
        var world = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 40 });
        Production.Daily(world);
        for (int step = 0; step < Markets.DailyStepNames.Length; step++)
            Markets.DailyStep(world, step);
        Assert.Throws<ArgumentOutOfRangeException>(() => Markets.DailyStep(world, Markets.DailyStepNames.Length));
    }

    // ---- Clearing and settlement ----

    /// <summary>
    /// A small world with every offer, order and stand-in cleared, and two grain sellers and
    /// two grain buyers (food plants) in the region of state 0.
    /// </summary>
    private sealed class GrainMarket
    {
        public readonly SimState World = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 40 });
        public readonly int Market, SellerA, SellerB, BuyerA, BuyerB, StateA, StateB;

        public GrainMarket()
        {
            Array.Clear(World.Scratch.Offer);
            Array.Clear(World.Scratch.Order);
            TestScratch.MarkAllActive(World);
            Array.Clear(World.Markets.Supply);
            Array.Clear(World.Markets.Demand);
            Array.Clear(World.Markets.StandInBase);
            StateA = 0;
            StateB = Enumerable.Range(1, World.States.Count - 1).First(s => World.States.Region[s] == World.States.Region[0]);
            Market = Markets.RegionalMarket(World, StateA, Product("grain"));
            int lines = Data.Lines.Count, farm = Line("farm/main");
            SellerA = StateA * lines + farm;
            SellerB = StateB * lines + farm;
            var slots = Data.StockSlots;
            int food = Array.IndexOf(Data.Buildings.Id, "food_processor");
            int slot = Array.IndexOf(slots.SlotProduct, Product("grain"), slots.BuildingStart[food]); // absolute index
            BuyerA = StateA * slots.TotalSlots + slot;
            BuyerB = StateB * slots.TotalSlots + slot;
        }

        public void Offer(int row, string qty)
        {
            World.Scratch.Offer[row] = F(qty);
            World.Establishments.OutputStock[row] = F(qty);
            World.Markets.Supply[Market] += F(qty);
        }

        public void Order(int row, string qty)
        {
            World.Scratch.Order[row] = F(qty);
            World.Establishments.InputStock[row] = Fixed.Zero;
            World.Markets.Demand[Market] += F(qty);
        }
    }

    [Fact]
    public void Short_SellersSellOut_BuyersShareWhatThereIs()
    {
        var g = new GrainMarket();
        g.Offer(g.SellerA, "100");
        g.Offer(g.SellerB, "50");
        g.Order(g.BuyerA, "100");
        g.Order(g.BuyerB, "100");
        Markets.Daily(g.World);

        Assert.Equal(Fixed.Zero, g.World.Establishments.OutputStock[g.SellerA]);
        Assert.Equal(Fixed.Zero, g.World.Establishments.OutputStock[g.SellerB]);
        Assert.Equal(F("75"), g.World.Establishments.InputStock[g.BuyerA]);
        Assert.Equal(F("75"), g.World.Establishments.InputStock[g.BuyerB]);
        Assert.Equal(F("0.75"), g.World.Markets.FillRatio[g.Market]);
        // The only grain market with any trade, so the world gap is this market's: g = 50 / 200
        // = 0.25. World price up 0.5% from 30 a batch; the basis up 5% × 30.15 × 0.25 = 0.3768.
        int grain = Product("grain");
        Assert.Equal(F("30.15"), g.World.Markets.WorldPrice[grain]);
        Assert.Equal(F("0.3768"), g.World.Markets.Basis[g.Market]);
        Assert.Equal(F("30.5268"), g.World.Markets.Price[g.Market]);
    }

    [Fact]
    public void Surplus_BuyersAndStandInAreServed_SellersKeepTheRest()
    {
        var g = new GrainMarket();
        g.World.Markets.StandInBase[g.Market] = F("100");
        g.Offer(g.SellerA, "200");
        g.Offer(g.SellerB, "100");
        g.Order(g.BuyerA, "100");
        Markets.Daily(g.World);

        // Demand 200 (100 + the stand-in's 100) of 300 offered: each seller sells two thirds.
        Fixed soldA = F("200") - g.World.Establishments.OutputStock[g.SellerA];
        Fixed soldB = F("100") - g.World.Establishments.OutputStock[g.SellerB];
        Assert.Equal(F("200"), soldA + soldB); // exact: nothing lost to rounding
        Assert.True(Fixed.Abs(soldA - F("133.3333")) <= Fixed.FromRaw(1));
        Assert.Equal(F("100"), g.World.Establishments.InputStock[g.BuyerA]);
        Assert.Equal(Fixed.One, g.World.Markets.FillRatio[g.Market]);
        Assert.True(g.World.Markets.Price[g.Market] < Fixed.FromInt(30));
    }

    [Fact]
    public void Settlement_MovesMoneyFromBuyerToSellerAtTodaysPrice()
    {
        var g = new GrainMarket();
        g.World.Markets.Price[g.Market] = Fixed.FromInt(40); // 0.4 a t
        g.World.Establishments.ContractPrice[g.BuyerB] = Fixed.FromInt(40); // contract at the same price
        g.Offer(g.SellerA, "1000");
        g.Order(g.BuyerB, "1000");
        int seller = g.World.States.Owner[g.StateA] * Data.Buildings.Count + Array.IndexOf(Data.Buildings.Id, "farm");
        int buyer = g.World.States.Owner[g.StateB] * Data.Buildings.Count + Array.IndexOf(Data.Buildings.Id, "food_processor");
        Fixed sellerCash = g.World.Corporations.Cash[seller], buyerCash = g.World.Corporations.Cash[buyer];
        Markets.Daily(g.World);

        if (seller == buyer)
        {
            Assert.Equal(sellerCash, g.World.Corporations.Cash[seller]);
            return;
        }
        Assert.Equal(sellerCash + F("400"), g.World.Corporations.Cash[seller]); // 1,000 t × 40 ÷ 100
        Assert.Equal(buyerCash - F("400"), g.World.Corporations.Cash[buyer]);
    }

    [Fact]
    public void UnsoldHousing_IsLost()
    {
        var world = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 40 });
        Array.Clear(world.Markets.StandInBase);
        for (int t = 0; t < 3; t++)
            SimTick.Run(world);
        int lines = Data.Lines.Count;
        for (int s = 0; s < world.States.Count; s++)
            for (int l = 0; l < lines; l++)
                if (Data.Products.Pricing[Data.Lines.Output[l]] == PricingRegime.Rent)
                    Assert.Equal(Fixed.Zero, world.Establishments.OutputStock[s * lines + l]);
    }

    // ---- The whole world ----

    [Fact]
    public void BalancedStart_HoldsPrices()
    {
        // The test world starts with stocks at target, markup goods at their pricing
        // equilibrium and the stand-in taking each market's surplus, so the first days barely
        // move any price: none by more than 0.5% in 5 days.
        var world = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 200 });
        var start = (Fixed[])world.Markets.Price.Clone();
        for (int t = 0; t < 5; t++)
            SimTick.Run(world);
        int moved = 0, clearing = 0;
        for (int m = 0; m < world.Markets.Count; m++)
        {
            if (!Markets.Clears(world, m) || world.Markets.Supply[m] == Fixed.Zero)
                continue;
            clearing++;
            if (Fixed.Abs(world.Markets.Price[m] - start[m]) * 200 > start[m])
                moved++;
        }
        Assert.True(clearing > 100, $"only {clearing} active markets");
        Assert.True(moved * 20 <= clearing, $"{moved} of {clearing} prices moved more than 0.5% in 5 days");
    }

    [Fact]
    public void SupplyShock_RaisesTheWorldPriceAndTheRegionsBasis()
    {
        // Halve every grain farm's capital in one region: output halves, the regional gap opens,
        // the world price climbs by k × the world gap and the region's basis by 5% of it × the
        // regional gap, while that region's buyers are rationed.
        var world = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 200 });
        int grain = Product("grain"), lines = Data.Lines.Count, products = Data.Products.Count;
        int region = world.States.Region[0];
        int market = Markets.RegionalMarket(world, 0, grain);
        for (int s = 0; s < world.States.Count; s++)
            if (world.States.Region[s] == region)
                for (int l = 0; l < lines; l++)
                    if (Data.Lines.Output[l] == grain)
                        for (int g = 0; g < DataCounts.GenerationsPerLine; g++)
                            world.Establishments.Capital[(s * lines + l) * DataCounts.GenerationsPerLine + g] /= 2;
        Fixed reference = Markets.ReferenceBatchPrice(world, market);

        Fixed worldPrice = reference, basis = Fixed.Zero;
        for (int t = 0; t < 30; t++)
        {
            SimTick.Run(world);
            Fixed worldSupply = Fixed.Zero, worldDemand = Fixed.Zero;
            for (int r = 0; r < world.Regions.Count; r++)
            {
                worldSupply += world.Markets.Supply[r * products + grain];
                worldDemand += world.Markets.Demand[r * products + grain];
            }
            worldPrice = Markets.GapRule(worldPrice, reference, Data.Products.DailyRate[grain], worldSupply, worldDemand);
            basis = Markets.BasisRule(basis, worldPrice, world.Markets.Supply[market], world.Markets.Demand[market]);
            Assert.Equal(worldPrice, world.Markets.WorldPrice[grain]);
            Assert.Equal(basis, world.Markets.Basis[market]);
            Assert.Equal(worldPrice + basis, world.Markets.Price[market]);
        }
        Assert.True(world.Markets.Basis[market] > reference * F("0.05"), $"the basis only reached {world.Markets.Basis[market]}");
        Assert.True(world.Markets.WorldPrice[grain] > reference, "one short region should lift the world price a little");
        Assert.True(world.Markets.FillRatio[market] < Fixed.One);
    }

    // ---- The basis rule ----

    [Fact]
    public void BasisRule_MovesFivePercentOfTheWorldPriceAtFullGap()
    {
        Assert.Equal(F("1.5"), Markets.BasisRule(Fixed.Zero, Ref, Fixed.Zero, F("100")));   // g = 1
        Assert.Equal(F("-0.75"), Markets.BasisRule(Fixed.Zero, Ref, F("200"), F("100")));  // g = -0.5
        Assert.Equal(F("2"), Markets.BasisRule(F("2"), Ref, F("1000"), F("1009")));         // dead band
    }

    [Fact]
    public void BasisRule_StaysWithinHalfTheWorldPrice()
    {
        Assert.Equal(F("15"), Markets.BasisRule(F("14.5"), Ref, Fixed.Zero, F("100")));
        Assert.Equal(F("-15"), Markets.BasisRule(F("-14.5"), Ref, F("100"), Fixed.Zero));
        // A falling world price pulls an out-of-bound basis back inside.
        Assert.Equal(F("10"), Markets.BasisRule(F("15"), F("20"), F("100"), F("100")));
    }

    [Fact]
    public void ShortAndLongRegions_SplitByBasis_WhileTheWorldPriceHolds()
    {
        // One grain market short by 100, another long by 100: the world balances, so the world
        // price holds; the short region's price rises above it and the long one's falls below.
        var g = new GrainMarket();
        int grain = Product("grain");
        int other = Enumerable.Range(0, g.World.States.Count).First(s => g.World.States.Region[s] != g.World.States.Region[0]);
        int otherMarket = Markets.RegionalMarket(g.World, other, grain);
        g.Offer(g.SellerA, "100");
        g.Order(g.BuyerA, "200");
        g.World.Markets.Supply[otherMarket] = F("200");
        g.World.Markets.Demand[otherMarket] = F("100");
        Markets.Daily(g.World);

        Assert.Equal(Ref, g.World.Markets.WorldPrice[grain]);
        Assert.Equal(F("0.75"), g.World.Markets.Basis[g.Market]);        // 5% × 30 × 0.5
        Assert.Equal(F("-0.75"), g.World.Markets.Basis[otherMarket]);
        Assert.Equal(F("30.75"), g.World.Markets.Price[g.Market]);
        Assert.Equal(F("29.25"), g.World.Markets.Price[otherMarket]);
    }

    [Fact]
    public void MarkupGoods_HaveNoBasisOrWorldPrice_AndIgnoreTheGap()
    {
        var g = new GrainMarket();
        int machinery = Product("machinery");
        int market = Markets.RegionalMarket(g.World, 0, machinery);
        g.World.Markets.Supply[market] = F("50");
        g.World.Markets.Demand[market] = F("100");
        Fixed before = g.World.Markets.Price[market];
        Markets.Daily(g.World); // no offers today: the price holds, whatever the gap
        Assert.Equal(before, g.World.Markets.Price[market]);
        Assert.Equal(Fixed.Zero, g.World.Markets.Basis[market]);
        Assert.Equal(Fixed.Zero, g.World.Markets.WorldPrice[machinery]);
    }

    // ---- Markup goods ----

    [Fact]
    public void MarkupGoods_SellersGetTheirOwnAsk_BuyersPayTheAverage()
    {
        // Two machinery works in one region, asking reference and 1.2× reference a batch, each
        // offering 10; the market price is the offer-weighted average, 1.1× reference. Supply
        // covers demand, so each sells 5, at its own ask.
        var g = new GrainMarket();
        int machinery = Product("machinery"), lines = Data.Lines.Count, line = Line("machinery_works/main");
        int market = Markets.RegionalMarket(g.World, g.StateA, machinery);
        int rowA = g.StateA * lines + line, rowB = g.StateB * lines + line;
        var est = g.World.Establishments;
        Fixed reference = Markets.ReferenceBatchPrice(g.World, market);
        Fixed askA = reference, askB = reference * F("1.2");
        est.Price[rowA] = askA;
        est.Price[rowB] = askB;
        foreach (int row in new[] { rowA, rowB })
        {
            g.World.Scratch.Offer[row] = Fixed.FromInt(10);
            est.OutputStock[row] = Fixed.FromInt(10);
        }
        g.World.Markets.Supply[market] = Fixed.FromInt(20);
        g.World.Markets.Demand[market] = Fixed.FromInt(10);
        int ownerA = est.Owner[(g.StateA * Data.Buildings.Count + Data.Lines.Building[line]) * Sim.Core.Stores.EstablishmentStore.MaxOwners];
        int ownerB = est.Owner[(g.StateB * Data.Buildings.Count + Data.Lines.Building[line]) * Sim.Core.Stores.EstablishmentStore.MaxOwners];
        Fixed cashA = g.World.Corporations.Cash[ownerA], cashB = g.World.Corporations.Cash[ownerB];

        Markets.Daily(g.World);

        Fixed batch = Data.Products.Batch[machinery];
        Assert.Equal(reference * F("1.1"), g.World.Markets.Price[market]);
        Assert.Equal(Fixed.FromInt(5), est.OutputStock[rowA]);
        Assert.Equal(Fixed.FromInt(5), est.OutputStock[rowB]);
        if (ownerA != ownerB)
        {
            Assert.Equal(cashA + Fixed.MulDiv(Fixed.FromInt(5), askA, batch), g.World.Corporations.Cash[ownerA]);
            Assert.Equal(cashB + Fixed.MulDiv(Fixed.FromInt(5), askB, batch), g.World.Corporations.Cash[ownerB]);
        }
        else
        {
            Assert.Equal(cashA + Fixed.MulDiv(Fixed.FromInt(5), askA, batch) + Fixed.MulDiv(Fixed.FromInt(5), askB, batch), g.World.Corporations.Cash[ownerA]);
        }
    }
}
