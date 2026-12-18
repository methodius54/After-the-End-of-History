using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>Price floors (Phase 1 spec 9.6, SPEC-022; step 2.5c): support buying into the national stockpile, and top-ups.</summary>
public class PriceFloorTests
{
    private static readonly int Products = TestData.Static.Products.Count;
    private static readonly int Grain = TestCommands.Product("grain");

    /// <summary>
    /// The test world with slot 0 given to <paramref name="nation"/>. With a
    /// <paramref name="glutted"/> market, the stand-in buyer there wants half as much, so sellers
    /// are left with unsold output (the test world is otherwise sized so markets just clear).
    /// </summary>
    private static SimState World(int nation, int glutted = -1)
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.Slots.Nation[0] = nation;
        if (glutted >= 0)
            state.Markets.StandInBase[glutted] /= 2;
        return state;
    }

    private static Fixed Reference(int product) => TestData.Static.Products.ReferencePrice[product] * TestData.Static.Products.Batch[product];

    /// <summary>A nation that sells grain and its grain market, with that market's first-day price.</summary>
    private static (int nation, int market, Fixed price) GrainSeller()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(state);
        int lines = state.Data.Lines.Count;
        for (int row = 0; row < state.Establishments.LineRowCount; row++)
            if (state.Data.Lines.Output[row % lines] == Grain && state.Scratch.Offer[row] != Fixed.Zero)
            {
                int s = row / lines;
                int m = Markets.RegionalMarket(state, s, Grain);
                return (state.States.Owner[s], m, state.Markets.Price[m]);
            }
        throw new InvalidOperationException("nobody sells grain");
    }

    private static SimState RunWithFloor(int nation, int product, Fixed floor, int ticks, int glutted = -1)
    {
        var state = World(nation, glutted);
        var results = new CommandResult[1];
        SimTick.Run(state, new[] { Command.SetPriceFloor(0, 0, 0, product, floor) }, results);
        Assert.Equal(CommandResult.Ok, results[0]);
        for (int t = 1; t < ticks; t++)
            SimTick.Run(state);
        return state;
    }

    // ---- The command ----

    [Fact]
    public void SetPriceFloor_AcceptsStorableGoodsWithinThePriceBounds_BelowAnyCap()
    {
        var (nation, _, _) = GrainSeller();
        var state = World(nation);
        int housing = TestCommands.Product("housing"), electricity = TestCommands.Product("electricity");
        Fixed reference = Reference(Grain);
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, reference)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, Fixed.Zero)));
        Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, housing, Reference(housing))));
        Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, electricity, Reference(electricity))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, reference / 10)));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, reference * 6)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, -1, reference)));

        // A floor must stay below the nation's cap on the same good, and a cap above its floor.
        CommandProcessor.ApplyAll(state, new[] { Command.SetPriceCap(0, 0, 0, Grain, reference) });
        Assert.Equal(CommandResult.ConflictingPolicy, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, reference)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, reference / 2)));
        CommandProcessor.ApplyAll(state, new[] { Command.SetPriceFloor(0, 0, 1, Grain, reference / 2) });
        Assert.Equal(CommandResult.ConflictingPolicy, CommandProcessor.Validate(state, Command.SetPriceCap(0, 0, 0, Grain, reference / 2)));
        Assert.Equal(nation * Products + Grain, Array.FindIndex(state.Nations.PriceFloor, f => f != Fixed.Zero));
    }

    [Fact]
    public void SetPriceFloor_Intervention_OnlyOnBenchmarkGoods_AndPlannedNationsOnlyIntervene()
    {
        var (nation, _, _) = GrainSeller();
        var state = World(nation);
        int food = TestCommands.Product("processed_food");
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, Reference(Grain), FloorMode.Intervention)));
        Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, food, Reference(food), FloorMode.Intervention)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, food, Reference(food))));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, Reference(Grain), (FloorMode)2)));

        state.Nations.Regime[nation] = AllocationRegime.Planned;
        Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, Reference(Grain))));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, Reference(Grain), FloorMode.Intervention)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(0, 0, 0, Grain, Fixed.Zero))); // removing is always allowed

        CommandProcessor.ApplyAll(state, new[] { Command.SetPriceFloor(0, 0, 0, Grain, Reference(Grain), FloorMode.Intervention) });
        Assert.Equal(FloorMode.Intervention, state.Nations.FloorMode[nation * Products + Grain]);
        CommandProcessor.ApplyAll(state, new[] { Command.SetPriceFloor(0, 0, 0, Grain, Fixed.Zero) });
        Assert.Equal(FloorMode.Deficiency, state.Nations.FloorMode[nation * Products + Grain]);
    }

    [Fact]
    public void InterventionShare_FadesAcrossTheBandBelowTheFloor()
    {
        Fixed floor = Fixed.FromInt(100);
        Assert.Equal(Fixed.One, Markets.InterventionShare(floor, Fixed.FromInt(90)));
        Assert.Equal(Fixed.One, Markets.InterventionShare(floor, Fixed.FromInt(95)));
        Assert.Equal(Fixed.FromRatio(1, 2), Markets.InterventionShare(floor, Fixed.FromRatio(195, 2)));
        Assert.Equal(Fixed.Zero, Markets.InterventionShare(floor, Fixed.FromInt(100)));
        Assert.Equal(Fixed.Zero, Markets.InterventionShare(floor, Fixed.FromInt(110)));
    }

    [Fact]
    public void InterventionFloor_LiftsThePriceToJustBelowTheFloor_IntoTheStockpile()
    {
        // Steel in a market that just clears (no glut), floor 30% above the price: the state takes
        // the nation's offer off the market, the price climbs and settles in the band just below
        // the floor, and the stockpile holds what the market wouldn't pay the floor for. As a
        // deficiency payment the same floor leaves the price where it was.
        int steel = TestCommands.Product("steel");
        var start = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(start);
        // The smallest steel seller (nation × market): a nation that is most of its market would,
        // by taking its whole offer off the market, leave the region short and the price above
        // the floor while buyers rebuild their stocks (Europe on seed 2037 since step 3.0).
        int lines = start.Data.Lines.Count, nation = -1, market = -1;
        var offer = new Fixed[start.NationCount * start.Markets.Count];
        for (int row = 0; row < start.Establishments.LineRowCount; row++)
            if (start.Data.Lines.Output[row % lines] == steel && start.Scratch.Offer[row] != Fixed.Zero)
                offer[start.States.Owner[row / lines] * start.Markets.Count + Markets.RegionalMarket(start, row / lines, steel)] += start.Scratch.Offer[row];
        for (int k = 0; k < offer.Length; k++)
            if (offer[k] > Fixed.Zero && (nation < 0 || offer[k] < offer[nation * start.Markets.Count + market]))
            {
                nation = k / start.Markets.Count;
                market = k % start.Markets.Count;
            }
        Fixed floor = start.Markets.Price[market] * Fixed.FromRatio(13, 10);
        var state = RunWithFloor(nation, steel, floor, ticks: 1);
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.SetPriceFloor(1, 0, 0, steel, floor, FloorMode.Intervention)));
        SimTick.Run(state, new[] { Command.SetPriceFloor(1, 0, 0, steel, floor, FloorMode.Intervention) });
        // Since the test world was sized to its demand (step 3.0), markets run about 5% over use,
        // so taking even a small seller's offer off the market leaves it short: the price climbs
        // through the floor band, the state stops buying once it is above the floor, and buyers
        // rebuilding their stocks hold it there for a while. Before 3.0 markets had gluts and the
        // price settled just below the floor.
        Fixed stockpileAtFloor = Fixed.Zero;
        for (int t = 2; t < 120; t++)
        {
            SimTick.Run(state);
            if (stockpileAtFloor == Fixed.Zero && state.Markets.Price[market] > floor)
                stockpileAtFloor = state.Nations.Stockpile[nation * Products + steel];
        }
        Fixed price = state.Markets.Price[market];
        Assert.True(price >= floor * Fixed.FromRatio(95, 100), $"price {price} below the floor band ({floor})");
        Assert.True(stockpileAtFloor > Fixed.Zero);
        if (price > floor)
            Assert.Equal(stockpileAtFloor, state.Nations.Stockpile[nation * Products + steel]); // no buying above the floor
    }

    // ---- The floor at work ----

    [Fact]
    public void FloorBelowThePrice_ChangesNothing()
    {
        var (nation, _, price) = GrainSeller();
        var floored = RunWithFloor(nation, Grain, Fixed.Max(price / 2, Reference(Grain) / 5), ticks: 5);
        var free = World(nation);
        for (int t = 0; t < 5; t++)
            SimTick.Run(free);
        Assert.Equal(PolicyNeutralityTests.HashWithoutPolicies(free), PolicyNeutralityTests.HashWithoutPolicies(floored));
    }

    [Fact]
    public void BindingFloor_BuysTheUnsoldIntoTheStockpile_TopsUpSales_AndLiftsThePrice()
    {
        // A glutted market and a floor 30% above its price: each day the state buys the nation's unsold grain at the
        // floor and tops up its sales, the stockpile grows, the cost is recorded, and the support
        // buying lifts the regional price above where it goes without the floor.
        var (nation, market, price) = GrainSeller();
        Fixed floor = Fixed.Min(price * Fixed.FromRatio(13, 10), Reference(Grain) * 5);
        int i = nation * Products + Grain;
        var state = World(nation, market);
        var free = World(nation, market);
        SimTick.Run(state, new[] { Command.SetPriceFloor(0, 0, 0, Grain, floor) });
        SimTick.Run(free);
        Fixed stock = state.Nations.Stockpile[i];
        Assert.True(stock > Fixed.Zero, "nothing bought on the first day");
        Assert.True(state.Nations.FloorCost[i] >= Fixed.MulDiv(stock, floor, TestData.Static.Products.Batch[Grain]),
            $"cost {state.Nations.FloorCost[i]} doesn't cover buying {stock} at the floor");
        for (int t = 1; t < 30; t++)
        {
            SimTick.Run(state);
            SimTick.Run(free);
        }
        Assert.True(state.Nations.Stockpile[i] > stock, "the stockpile stopped growing");
        Assert.True(state.Markets.Price[market] > free.Markets.Price[market],
            $"price {state.Markets.Price[market]} not above {free.Markets.Price[market]} without the floor");
    }

    [Fact]
    public void RemovedFloor_StopsBuying_ButTheStockpileStillCostsStorage()
    {
        var (nation, market, price) = GrainSeller();
        Fixed floor = Fixed.Min(price * Fixed.FromRatio(13, 10), Reference(Grain) * 5);
        var state = RunWithFloor(nation, Grain, floor, ticks: 3, glutted: market);
        int i = nation * Products + Grain;
        SimTick.Run(state, new[] { Command.SetPriceFloor(3, 0, 0, Grain, Fixed.Zero) });
        Fixed stock = state.Nations.Stockpile[i];
        SimTick.Run(state);
        Assert.Equal(stock, state.Nations.Stockpile[i]);
        Fixed storage = Fixed.MulDiv(stock, TestData.Static.Products.ReferencePrice[Grain], Fixed.FromInt(30_000));
        Assert.True(storage > Fixed.Zero);
        Assert.Equal(storage, state.Nations.FloorCost[i]);
    }

    [Fact]
    public void FloorsAndCaps_RunAYearWithoutAllocatingOrBreakingTheLayout()
    {
        var (nation, _, price) = GrainSeller();
        var state = World(nation);
        int steel = TestCommands.Product("steel");
        SimTick.Run(state, new[]
        {
            Command.SetPriceFloor(0, 0, 0, Grain, Fixed.Min(price * Fixed.FromRatio(13, 10), Reference(Grain) * 5)),
            Command.SetPriceCap(0, 0, 1, steel, Reference(steel) / 2),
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
