using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>Price caps (Phase 1 spec 9.6, SPEC-023; step 2.5b): a domestic sub-market at the cap.</summary>
public class PriceCapTests
{
    /// <summary>
    /// The capping nation: the first that shares a region with another nation where both sell
    /// grain and steel (the majors each hold their regions alone on the test world). Slot 0 is
    /// given to it in every world these tests build.
    /// </summary>
    private static readonly int Nation = FindSharingNation();

    private static SimState World()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.Slots.Nation[0] = Nation;
        return state;
    }

    /// <summary>Per region and nation: did it sell <paramref name="product"/> on the first day?</summary>
    private static bool[,] Sellers(SimState state, int product)
    {
        var sells = new bool[state.Regions.Count, state.NationCount];
        int lines = state.Data.Lines.Count;
        for (int row = 0; row < state.Establishments.LineRowCount; row++)
        {
            int s = row / lines;
            if (state.Data.Lines.Output[row % lines] == product && state.Scratch.Offer[row] != Fixed.Zero)
                sells[state.States.Region[s], state.States.Owner[s]] = true;
        }
        return sells;
    }

    private static int FindSharingNation()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(state);
        var grain = Sellers(state, TestCommands.Product("grain"));
        var steel = Sellers(state, TestCommands.Product("steel"));
        for (int n = 0; n < state.NationCount; n++)
            for (int r = 0; r < state.Regions.Count; r++)
            {
                if (!grain[r, n] || !steel[r, n])
                    continue;
                bool otherGrain = false, otherSteel = false;
                for (int o = 0; o < state.NationCount; o++)
                {
                    if (o == n) continue;
                    otherGrain |= grain[r, o];
                    otherSteel |= steel[r, o];
                }
                if (otherGrain && otherSteel)
                    return n;
            }
        throw new InvalidOperationException("no nation shares a region where it and another nation sell grain and steel");
    }

    /// <summary>A regional market for <paramref name="id"/> where the capping nation and another nation both sell, and its first-day price.</summary>
    private static (int market, Fixed price) SharedMarket(string id)
    {
        var state = World();
        SimTick.Run(state);
        int product = TestCommands.Product(id);
        int products = state.Data.Products.Count;
        var sells = Sellers(state, product);
        for (int r = 0; r < state.Regions.Count; r++)
        {
            if (!sells[r, Nation])
                continue;
            for (int o = 0; o < state.NationCount; o++)
                if (o != Nation && sells[r, o])
                    return (r * products + product, state.Markets.Price[r * products + product]);
        }
        throw new InvalidOperationException($"no shared region for {id}");
    }

    private static SimState RunWithCap(int product, Fixed cap, int ticks = 1)
    {
        var state = World();
        var results = new CommandResult[1];
        SimTick.Run(state, new[] { Command.SetPriceCap(0, 0, 0, product, cap) }, results);
        Assert.Equal(CommandResult.Ok, results[0]);
        for (int t = 1; t < ticks; t++)
            SimTick.Run(state);
        return state;
    }

    private static int Group(SimState state, int market, int nation = -1)
    {
        int products = state.Data.Products.Count;
        return state.Scratch.PairOf[market / products * state.NationCount + (nation < 0 ? Nation : nation)] * products + market % products;
    }

    // ---- The command ----

    [Fact]
    public void SetPriceCap_AcceptsGoodsAndElectricityWithinThePriceBounds_Only()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        int grain = TestCommands.Product("grain");
        Fixed reference = state.Data.Products.ReferencePrice[grain] * state.Data.Products.Batch[grain];

        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, reference)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, Fixed.Zero)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, reference / 5)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, reference * 5)));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, reference / 5 - Fixed.FromRaw(1))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, reference * 5 + Fixed.FromRaw(1))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, grain, Fixed.FromRaw(-1))));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, -1, reference)));
        int electricity = TestCommands.Product("electricity");
        Fixed power = state.Data.Products.ReferencePrice[electricity] * state.Data.Products.Batch[electricity];
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, electricity, power))); // electricity: SG-023's follow-up
        foreach (string id in new[] { "housing", "compute", "telecoms", "healthcare" })
            Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, TestCommands.Product(id), reference)));
    }

    // ---- The sub-market ----

    [Theory]
    [InlineData("grain")] // benchmark good
    [InlineData("steel")] // markup good
    public void BindingCap_ServesTheNationFromItsOwnSellersAtTheCap(string id)
    {
        var (market, price) = SharedMarket(id);
        Fixed cap = price / 2;
        var state = RunWithCap(market % state0Products, cap);
        int g = Group(state, market);
        var scratch = state.Scratch;
        Fixed batch = state.Data.Products.Batch[market % state0Products];

        Assert.Equal(1, scratch.CappedMarket[market]);
        // Imports stop: the nation is served no more than its own sellers offered.
        Assert.True(scratch.CapServed[g] <= scratch.CapSupply[g]);
        Assert.True(scratch.CapServed[g] > Fixed.Zero);
        // Every unit served in the sub-market is paid at the cap (contracts at no more than it).
        Fixed atCap = Fixed.MulDiv(scratch.CapServed[g], cap, batch);
        Assert.True(scratch.CapPaid[g] <= atCap + Fixed.FromRatio(1, 100), $"{scratch.CapPaid[g]} > {atCap}");
        Assert.True(scratch.CapPaid[g] >= atCap * Fixed.FromRatio(95, 100), $"{scratch.CapPaid[g]} well below {atCap}");
    }

    private static readonly int state0Products = TestData.Static.Products.Count;

    [Theory]
    [InlineData("grain")]
    [InlineData("steel")]
    public void BindingCap_DoesNotLowerWhatForeignSellersArePaid(string id)
    {
        // The regional pool's money per unit of value at the sellers' own prices is the same
        // with and without the cap: capped buyers pay into their own sub-market, not this pool.
        var (market, price) = SharedMarket(id);
        int product = market % state0Products;
        var capped = RunWithCap(product, price / 2);
        var free = World();
        SimTick.Run(free);

        Fixed cappedRatio = capped.Scratch.BuyerPaid[market] / capped.Scratch.SellerValue[market];
        Fixed freeRatio = free.Scratch.BuyerPaid[market] / free.Scratch.SellerValue[market];
        Assert.InRange((cappedRatio - freeRatio).Raw, -Fixed.Scale / 50, Fixed.Scale / 50); // within 2 points
    }

    [Fact]
    public void CapAboveThePrice_ChangesNothing()
    {
        var (market, price) = SharedMarket("grain");
        int product = market % state0Products;
        var capped = RunWithCap(product, Fixed.Min(price * 5, (TestData.Static.Products.ReferencePrice[product] * TestData.Static.Products.Batch[product]) * 5), ticks: 5);
        var free = World();
        for (int t = 0; t < 5; t++)
            SimTick.Run(free);
        Assert.Equal(PolicyNeutralityTests.HashWithoutPolicies(free), PolicyNeutralityTests.HashWithoutPolicies(capped));
    }

    [Fact]
    public void ImportShare_FadesAcrossTheBandAboveTheCap()
    {
        Fixed cap = Fixed.FromInt(100);
        Assert.Equal(Fixed.One, Markets.ImportShare(cap, Fixed.FromInt(100)));
        Assert.Equal(Fixed.FromRatio(1, 2), Markets.ImportShare(cap, Fixed.FromRatio(205, 2)));
        Assert.Equal(Fixed.Zero, Markets.ImportShare(cap, Fixed.FromInt(105)));
        Assert.Equal(Fixed.Zero, Markets.ImportShare(cap, Fixed.FromInt(200)));
    }

    [Fact]
    public void SmallSeller_GrainCapSettlesInsteadOfSwitching()
    {
        // SPEC-026's measurement: the nation with the smallest share of a shared region's grain
        // supply (3% on seed 2037) caps grain at 0.8 × the first day's price. Before the fade the
        // cap switched on and off 18 times in 120 days; now the price settles in the band above
        // the cap with partial imports.
        var start = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(start);
        int grain = TestCommands.Product("grain"), products = start.Data.Products.Count, lines = start.Data.Lines.Count;
        var supply = new Fixed[start.Regions.Count, start.NationCount];
        var total = new Fixed[start.Regions.Count];
        for (int row = 0; row < start.Establishments.LineRowCount; row++)
        {
            if (start.Data.Lines.Output[row % lines] != grain)
                continue;
            int s = row / lines, r = start.States.Region[s];
            supply[r, start.States.Owner[s]] += start.Scratch.Offer[row];
            total[r] += start.Scratch.Offer[row];
        }
        int nation = -1, market = -1;
        Fixed smallest = Fixed.One;
        for (int r = 0; r < start.Regions.Count; r++)
            for (int n = 0; n < start.NationCount; n++)
                if (supply[r, n] != Fixed.Zero && supply[r, n] != total[r] && supply[r, n] / total[r] < smallest)
                {
                    smallest = supply[r, n] / total[r];
                    nation = n;
                    market = r * products + grain;
                }
        Fixed cap = start.Markets.Price[market] * Fixed.FromRatio(8, 10);

        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.Slots.Nation[0] = nation;
        SimTick.Run(state, new[] { Command.SetPriceCap(0, 0, 0, grain, cap) });
        int switches = 0;
        bool was = Markets.BindingCap(state, nation, market) != Fixed.Zero;
        for (int t = 1; t < 120; t++)
        {
            SimTick.Run(state);
            bool now = Markets.BindingCap(state, nation, market) != Fixed.Zero;
            if (now != was)
                switches++;
            was = now;
        }
        Assert.True(switches <= 3, $"{switches} switches");
        Fixed price = state.Markets.Price[market];
        Assert.InRange(price.Raw, cap.Raw, (cap * Fixed.FromRatio(105, 100)).Raw);
        Assert.True(state.Scratch.CapImported[Group(state, market, nation)] > Fixed.Zero, "no imports in the band");
    }

    // ---- Electricity (SG-023's follow-up) ----

    /// <summary>
    /// The nation with the smallest share of a shared region's electricity supply, its market,
    /// and that market's first-day price.
    /// </summary>
    private static (int nation, int market, Fixed price) SmallElectricitySeller()
    {
        var start = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(start);
        int power = TestCommands.Product("electricity"), products = start.Data.Products.Count, lines = start.Data.Lines.Count;
        var supply = new Fixed[start.Regions.Count, start.NationCount];
        var total = new Fixed[start.Regions.Count];
        for (int row = 0; row < start.Establishments.LineRowCount; row++)
        {
            if (start.Data.Lines.Output[row % lines] != power)
                continue;
            int s = row / lines, r = start.States.Region[s];
            supply[r, start.States.Owner[s]] += start.Scratch.Offer[row];
            total[r] += start.Scratch.Offer[row];
        }
        int nation = -1, market = -1;
        Fixed smallest = Fixed.One;
        for (int r = 0; r < start.Regions.Count; r++)
            for (int n = 0; n < start.NationCount; n++)
                if (supply[r, n] != Fixed.Zero && supply[r, n] != total[r] && supply[r, n] / total[r] < smallest)
                {
                    smallest = supply[r, n] / total[r];
                    nation = n;
                    market = r * products + power;
                }
        return (nation, market, start.Markets.Price[market]);
    }

    private static Fixed NationDraw(SimState state, int nation, int market)
    {
        int buildings = state.Data.Buildings.Count, networks = state.Data.Networks.Count;
        int n = state.Data.Networks.IndexOf[market % state.Data.Products.Count];
        Fixed drawn = Fixed.Zero;
        for (int a = 0; a < state.Scratch.ActiveCount; a++)
        {
            int e = state.Scratch.Active[a], s = e / buildings;
            if (state.States.Owner[s] == nation && Markets.RegionalMarket(state, s, market % state.Data.Products.Count) == market)
                drawn += state.Scratch.NetworkOrder[e * networks + n];
        }
        return drawn;
    }

    [Fact]
    public void ElectricityCapAboveThePrice_ChangesNothing()
    {
        var (nation, market, price) = SmallElectricitySeller();
        int power = market % state0Products;
        var capped = TestWorldGenerator.Generate(TestData.Static, 2037);
        capped.Slots.Nation[0] = nation;
        SimTick.Run(capped, new[] { Command.SetPriceCap(0, 0, 0, power, Fixed.Min(price * 4, TestData.Static.Products.ReferencePrice[power] * TestData.Static.Products.Batch[power] * 5)) });
        var free = TestWorldGenerator.Generate(TestData.Static, 2037);
        free.Slots.Nation[0] = nation;
        SimTick.Run(free);
        for (int t = 1; t < 5; t++)
        {
            SimTick.Run(capped);
            SimTick.Run(free);
        }
        Assert.Equal(PolicyNeutralityTests.HashWithoutPolicies(free), PolicyNeutralityTests.HashWithoutPolicies(capped));
    }

    [Fact]
    public void BindingElectricityCap_ServesTheNationAtTheCap_FromItsOwnPlantsFirst()
    {
        // A small producer caps electricity at 0.8 × the price. Its buyers are served from its own
        // plants first, imports stop outside the fade band, so its establishments draw less than
        // without the cap; what they draw is paid at the cap into its own pool; and the cap stays
        // in force (no switching) for 60 days.
        var (nation, market, price) = SmallElectricitySeller();
        int power = market % state0Products;
        Fixed cap = price * Fixed.FromRatio(8, 10);
        var capped = TestWorldGenerator.Generate(TestData.Static, 2037);
        capped.Slots.Nation[0] = nation;
        var free = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(capped, new[] { Command.SetPriceCap(0, 0, 0, power, cap) });
        SimTick.Run(free);
        int switches = 0;
        bool was = Markets.BindingCap(capped, nation, market) != Fixed.Zero;
        for (int t = 1; t < 60; t++)
        {
            SimTick.Run(capped);
            SimTick.Run(free);
            bool now = Markets.BindingCap(capped, nation, market) != Fixed.Zero;
            if (now != was)
                switches++;
            was = now;
        }
        Assert.True(was, "the cap isn't binding after 60 days");
        Assert.True(switches <= 3, $"{switches} switches");
        Assert.True(NationDraw(capped, nation, market) < NationDraw(free, nation, market), "the capped nation drew no less than without the cap");
        int g = Group(capped, market, nation);
        Fixed drawn = NationDraw(capped, nation, market);
        Fixed atCap = Fixed.MulDiv(drawn, cap, TestData.Static.Products.Batch[power]);
        Assert.True(capped.Scratch.CapPaid[g] + capped.Scratch.BuyerPaid[market] >= atCap * Fixed.FromRatio(99, 100), "buyers didn't pay the cap");
        Assert.Null(SimStateLayout.FindProblem(capped));
    }

    [Fact]
    public void RemovingTheCap_RestoresTheUncappedPath()
    {
        var (market, price) = SharedMarket("grain");
        int product = market % state0Products;
        var state = RunWithCap(product, price / 2);
        Assert.Equal(1, state.Scratch.CapsActive);
        SimTick.Run(state, new[] { Command.SetPriceCap(1, 0, 0, product, Fixed.Zero) });
        Assert.Equal(0, state.Scratch.CapsActive);
    }

    [Fact]
    public void CapsAndSubsidiesTogether_RunAYearWithoutAllocatingOrBreakingInvariants()
    {
        var (market, price) = SharedMarket("grain");
        int grain = market % state0Products;
        var state = World();
        SimTick.Run(state, new[]
        {
            Command.SetPriceCap(0, 0, 0, grain, price / 2),
            Command.SetPriceCap(0, 0, 1, TestCommands.Product("steel"), SharedMarket("steel").price / 2),
            Command.SetSubsidy(0, 0, 2, grain, SubsidyKind.ConsumerPops, Fixed.FromRatio(1, 2)),
            Command.SetPriceCap(0, 0, 3, TestCommands.Product("electricity"), TestData.Static.Products.ReferencePrice[TestCommands.Product("electricity")] * TestData.Static.Products.Batch[TestCommands.Product("electricity")] * Fixed.FromRatio(7, 10)),
            Command.SetPriceCap(0, 1, 0, TestCommands.Product("processed_food"), TestData.Static.Products.ReferencePrice[TestCommands.Product("processed_food")] * TestData.Static.Products.Batch[TestCommands.Product("processed_food")] / 5),
        });
        for (int t = 0; t < 30; t++)
            SimTick.Run(state);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 330; t++)
            SimTick.Run(state);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Null(SimStateLayout.FindProblem(state));
    }
}
