using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Durables as stocks per pop (plan step 3.3b, spec 7.3).</summary>
public class DurablesTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int P => Data.Products.Count;
    private const int D = DataCounts.Durables;

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    private static int PopulatedState(SimState world)
    {
        for (int s = 0; s < world.States.Count; s++)
        {
            long people = 0;
            for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
                people += world.Pops.Size[i];
            if (people > 0)
                return s;
        }
        throw new InvalidOperationException("no people");
    }

    private static Fixed StateStock(SimState world, int s, int d)
    {
        Fixed total = Fixed.Zero;
        for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
            total += world.Pops.DurableStocks[i * D + d];
        return total;
    }

    private static void EmptyStocks(SimState world, int s)
    {
        for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
            for (int d = 0; d < D; d++)
                world.Pops.DurableStocks[i * D + d] = Fixed.Zero;
    }

    private static Fixed Demand(SimState world, int s, int d) =>
        world.States.HouseholdDemand[s * P + Data.Budget.DurableProduct[d]];

    [Fact]
    public void Data_HasSpec73sDurables()
    {
        string[] ids = { "cars", "consumer_electronics", "household_goods" };
        int[] lives = { 12, 4, 10 };
        for (int d = 0; d < D; d++)
        {
            Assert.Equal(ids[d], Data.Products.Id[Data.Budget.DurableProduct[d]]);
            Assert.Equal(Fixed.FromInt(lives[d]), Data.Budget.DurableLife[d]);
        }
    }

    [Fact]
    public void AtTarget_PopsBuyTheirDurablesBudget()
    {
        // At target, purchases = target ÷ life = the budget: the same demand as buying by budget
        // shares alone, which is what the test world's producers are sized to.
        var world = SmallWorld();
        int s = PopulatedState(world);
        var prices = new Fixed[P];
        var payShare = new Fixed[P];
        Spending.Prices(world, s, prices, payShare);
        var factor = new Fixed[Data.Budget.Count];
        var split = new Fixed[Data.Budget.Product.Length];
        Households.PriceFactors(Data, prices, factor, split);
        var expected = new Fixed[D];
        var quantity = new Fixed[P];
        for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
        {
            if (world.Pops.Size[i] == 0)
                continue;
            int o = world.Pops.Occupation[i];
            Array.Clear(quantity);
            Households.Spend(Data, world.Pops.Size[i], Fixed.Max(Fixed.Zero, world.Pops.Income[i]), Fixed.Zero,
                Data.Occupations.SavingRate[o], Data.Occupations.NeedsMultiplier[o], prices, payShare,
                world.Pops.Deposits[i] * Spending.WealthEffect, factor, split, quantity);
            for (int d = 0; d < D; d++)
                expected[d] += quantity[Data.Budget.DurableProduct[d]] * prices[Data.Budget.DurableProduct[d]] / SimCalendar.TicksPerYear;
        }
        Array.Clear(world.States.HouseholdCash);
        Spending.MonthlyState(world, s, durablesAtTarget: true);
        for (int d = 0; d < D; d++)
        {
            Assert.True(expected[d] > Fixed.Zero);
            Fixed gap = Fixed.Abs(Demand(world, s, d) - expected[d]);
            Assert.True(gap <= expected[d] / 1000 + Fixed.FromInt(1), $"durable {d}: demand {Demand(world, s, d)}, budget {expected[d]}");
        }
    }

    [Fact]
    public void BelowTarget_PopsBuyMore_AndCloseTheGapOverTheYears()
    {
        var world = SmallWorld();
        var control = SmallWorld();
        int s = PopulatedState(world);
        EmptyStocks(world, s);

        // The first month: 20% of the whole target a year, against the budget (target ÷ 12 for cars).
        var a = SmallWorld();
        var b = SmallWorld();
        EmptyStocks(a, s);
        Spending.MonthlyState(a, s);
        Spending.MonthlyState(b, s);
        Assert.True(Demand(a, s, 0) > Demand(b, s, 0) * 2, "an empty garage didn't raise car buying");

        // Stock follows S' = 0.2 (T − S): from nothing, about 1 − e^−1 = 63% of target after 5 years.
        for (int t = 0; t < 5 * SimCalendar.TicksPerYear; t++)
        {
            SimTick.Run(world);
            SimTick.Run(control);
        }
        Assert.Null(SimStateLayout.FindProblem(world));
        for (int d = 0; d < D; d++)
        {
            Fixed ratio = StateStock(world, s, d) / StateStock(control, s, d);
            Assert.True(ratio > Fixed.FromRatio(50, 100) && ratio < Fixed.FromRatio(85, 100), $"durable {d}: {ratio} of the control's stock after 5 years");
        }
    }

    [Fact]
    public void IncomeCut_LongLivedDurablesStopBeingBought_AndStocksWearOut()
    {
        // Above target, purchases = S ÷ life + 0.2 (T − S), below 0 once the target is under 58%
        // of the stock for cars (12 years) or 50% for household goods (10), and clamped to 0;
        // electronics (4) are still replaced down to 0. Income cut to a quarter puts every pop's
        // target well under both (halving doesn't always: richer pops' durables share rises a
        // band down, and the wealth effect stays). Stocks then wear out by stock ÷ life ÷ 12 a month.
        var world = SmallWorld();
        int s = PopulatedState(world);
        int start = world.States.PopStart[s], end = start + world.States.PopCount[s];
        for (int i = start; i < end; i++)
            world.Pops.Income[i] = world.Pops.Income[i] / 4;
        var before = new Fixed[D];
        for (int d = 0; d < D; d++)
            before[d] = StateStock(world, s, d);
        Array.Clear(world.States.HouseholdCash);
        Spending.MonthlyState(world, s);

        Assert.Equal(Fixed.Zero, Demand(world, s, 0));
        Assert.Equal(Fixed.Zero, Demand(world, s, 2));
        Assert.True(Demand(world, s, 1) > Fixed.Zero);
        for (int d = 0; d < D; d += 2)
        {
            Fixed expected = before[d] - before[d] / Data.Budget.DurableLife[d] / 12;
            Assert.True(Fixed.Abs(StateStock(world, s, d) - expected) <= Fixed.FromRatio(1, 100) * world.States.PopCount[s],
                $"durable {d}: {StateStock(world, s, d)}, expected {expected}");
        }
        for (int i = start; i < end; i++)
            for (int d = 0; d < D; d++)
                Assert.True(world.Pops.DurableStocks[i * D + d] >= Fixed.Zero);
    }
}
