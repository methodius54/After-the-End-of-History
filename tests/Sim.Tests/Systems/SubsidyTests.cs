using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>
/// Subsidies (Phase 1 spec 9.6, 9.8; step 2.5a): each moves money exactly as recorded in
/// <c>Nations.PolicyCost</c>, the state paying from nowhere until M6 (SG-022).
/// </summary>
public class SubsidyTests
{
    private const int Nation = 0; // slot 0 plays nation 0
    private static readonly Fixed Rate = Fixed.FromRatio(1, 4);

    /// <summary>Two worlds one tick on, one with the command applied: (with, without).</summary>
    private static (SimState with, SimState without) RunOneTick(params Command[] commands)
    {
        var with = TestWorldGenerator.Generate(TestData.Static, 2037);
        var without = TestWorldGenerator.Generate(TestData.Static, 2037);
        var results = new CommandResult[commands.Length];
        SimTick.Run(with, commands, results);
        Assert.All(results, r => Assert.Equal(CommandResult.Ok, r));
        SimTick.Run(without);
        return (with, without);
    }

    private static Fixed Cost(SimState state, int product, SubsidyKind kind) =>
        state.Nations.PolicyCost[NationStore.SubsidyIndex(Nation, product, state.Data.Products.Count, kind)];

    /// <summary>Corporations' cash, pops' deposits and the household purses: since 3.1 half of a day's profit reaches capitalist pops.</summary>
    private static Fixed TotalCash(SimState state)
    {
        Fixed total = Fixed.Zero;
        foreach (Fixed cash in state.Corporations.Cash)
            total += cash;
        foreach (Fixed deposits in state.Pops.Deposits)
            total += deposits;
        foreach (Fixed cash in state.States.HouseholdCash)
            total += cash; // the month's spending moves from deposits into the purses (3.3a)
        return total;
    }

    private static Fixed TotalCost(SimState state)
    {
        Fixed total = Fixed.Zero;
        foreach (Fixed cost in state.Nations.PolicyCost)
            total += cost;
        return total;
    }

    /// <summary>Firms end the day richer by exactly what the state paid (to a raw unit per payment).</summary>
    private static void AssertFirmsGainTheCost(SimState with, SimState without)
    {
        Fixed cost = TotalCost(with);
        Assert.True(cost > Fixed.Zero, "the subsidy cost nothing");
        Fixed gain = TotalCash(with) - TotalCash(without);
        Assert.InRange((gain - cost).Raw, -with.Establishments.Count, with.Establishments.Count);
    }

    [Theory]
    [InlineData("grain")]       // benchmark good
    [InlineData("steel")]       // markup good
    [InlineData("electricity")] // network
    public void ProducerSubsidy_PaysTheNationsSellersARateOnTopOfTheirTakings(string id)
    {
        int product = TestCommands.Product(id);
        var (with, without) = RunOneTick(Command.SetSubsidy(0, 0, 0, product, SubsidyKind.Producer, Rate));

        AssertFirmsGainTheCost(with, without);
        Assert.Equal(TotalCost(with), Cost(with, product, SubsidyKind.Producer));
        // Prices and quantities don't move on the day: only money.
        Assert.Equal(without.Markets.Price, with.Markets.Price);
        Assert.Equal(without.Markets.Demand, with.Markets.Demand);
    }

    [Theory]
    [InlineData("steel")]
    [InlineData("electricity")]
    public void FirmConsumerSubsidy_BuyersPayLess_SellersGetTheSame(string id)
    {
        int product = TestCommands.Product(id);
        var (with, without) = RunOneTick(Command.SetSubsidy(0, 0, 0, product, SubsidyKind.ConsumerFirms, Rate));

        AssertFirmsGainTheCost(with, without);
        Assert.Equal(TotalCost(with), Cost(with, product, SubsidyKind.ConsumerFirms));
        Assert.Equal(without.Markets.Price, with.Markets.Price);
    }

    [Fact]
    public void PopsConsumerSubsidy_RaisesTheNationsSliceOfTheStandIn_OnlyWhereItSells()
    {
        int product = TestCommands.Product("processed_food");
        var (with, without) = RunOneTick(Command.SetSubsidy(0, 0, 0, product, SubsidyKind.ConsumerPops, Rate));
        int products = with.Data.Products.Count;

        bool anyRaised = false;
        for (int m = 0; m < with.Markets.Count; m++)
        {
            bool nationHere = false;
            if (m < with.Markets.RegionalCount && m % products == product)
                for (int s = 0; s < with.States.Count; s++)
                    nationHere |= with.States.Owner[s] == Nation && with.States.Region[s] == m / products;
            if (nationHere && without.Markets.StandInBase[m] > Fixed.Zero)
            {
                Assert.True(with.Markets.Demand[m] > without.Markets.Demand[m], $"market {m}: demand didn't rise");
                anyRaised = true;
            }
            else
            {
                Assert.Equal(without.Markets.Demand[m], with.Markets.Demand[m]);
            }
        }
        Assert.True(anyRaised);
        Assert.True(Cost(with, product, SubsidyKind.ConsumerPops) > Fixed.Zero);
        Assert.Equal(TotalCost(with), Cost(with, product, SubsidyKind.ConsumerPops));
    }

    [Fact]
    public void PopsSlices_AddUpToTheWholeStandIn_WhenTheRateIsTiny()
    {
        // A 0.01% subsidy barely changes the slices, so their sum stays within truncation of the unsplit buyer.
        int product = TestCommands.Product("processed_food");
        var (with, without) = RunOneTick(Command.SetSubsidy(0, 0, 0, product, SubsidyKind.ConsumerPops, Fixed.FromRaw(1)));
        int products = with.Data.Products.Count;
        for (int r = 0; r < with.Regions.Count; r++)
        {
            int m = r * products + product;
            // The unsplit buyer: the stand-in's base plus what households ordered (3.3a), at the market price.
            Fixed whole = Fixed.MulDiv(without.Markets.StandInBase[m], Markets.ReferenceBatchPrice(with, m), with.Markets.Price[m])
                + Fixed.MulDiv(with.Scratch.HouseholdMoney[m], with.Data.Products.Batch[product], with.Markets.Price[m]);
            Fixed sliced = Markets.StandInDemand(with, m);
            Assert.InRange((sliced - whole).Raw, -10, whole.Raw / 1000 + 10);
        }
    }

    [Fact]
    public void FullPopsSubsidy_FacesTheLowestPrice_NotZero()
    {
        int product = TestCommands.Product("processed_food");
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        for (int t = 0; t < 3; t++)
            SimTick.Run(state, t == 0 ? new[] { Command.SetSubsidy(0, 0, 0, product, SubsidyKind.ConsumerPops, Fixed.One) } : default);
        Assert.True(Cost(state, product, SubsidyKind.ConsumerPops) > Fixed.Zero);
    }

    [Fact]
    public void EndingASubsidy_StopsItsCost()
    {
        int product = TestCommands.Product("steel");
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(state, new[] { Command.SetSubsidy(0, 0, 0, product, SubsidyKind.Producer, Rate) });
        Assert.True(TotalCost(state) > Fixed.Zero);
        SimTick.Run(state, new[] { Command.SetSubsidy(1, 0, 0, product, SubsidyKind.Producer, Fixed.Zero) });
        Assert.Equal(Fixed.Zero, TotalCost(state));
    }

    [Fact]
    public void Subsidies_AllocateNothing()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        var commands = new[]
        {
            Command.SetSubsidy(0, 0, 0, TestCommands.Product("grain"), SubsidyKind.Producer, Rate),
            Command.SetSubsidy(0, 0, 1, TestCommands.Product("steel"), SubsidyKind.ConsumerFirms, Rate),
            Command.SetSubsidy(0, 0, 2, TestCommands.Product("processed_food"), SubsidyKind.ConsumerPops, Rate),
        };
        SimTick.Run(state, commands);
        for (int t = 0; t < 30; t++)
            SimTick.Run(state); // warm up
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 30; t++)
            SimTick.Run(state);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
