using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Electricity, compute and telecoms as regional markets (Phase 1 spec 4.1, 9.1; plan step 2.4a).</summary>
public class NetworksTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Building(string id) => Array.IndexOf(Data.Buildings.Id, id);

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    /// <summary>An active establishment of the building in some state, or -1.</summary>
    private static int Active(SimState world, string building)
    {
        int b = Building(building);
        for (int s = 0; s < world.States.Count; s++)
        {
            int e = s * Data.Buildings.Count + b;
            if (Production.Utilisation(world, e) > Fixed.Zero)
                return e;
        }
        return -1;
    }

    [Fact]
    public void NetworkTable_ListsTheThreeNetworks_AndWhoDrawsThem()
    {
        var networks = Data.Networks;
        Assert.Equal(3, networks.Count);
        int electricity = networks.IndexOf[Product("electricity")];
        int compute = networks.IndexOf[Product("compute")];
        int telecoms = networks.IndexOf[Product("telecoms")];
        Assert.True(electricity >= 0 && compute >= 0 && telecoms >= 0);
        Assert.NotEqual(0, networks.BuildingDraws[Building("steel_mill")] & (1 << electricity));
        Assert.NotEqual(0, networks.BuildingDraws[Building("software_studio")] & (1 << telecoms));
        Assert.Equal(-1, networks.IndexOf[Product("steel")]);
    }

    [Fact]
    public void NetworkOrders_AreTheDemandInTheirMarkets()
    {
        var world = SmallWorld();
        Production.Daily(world);
        var networks = Data.Networks;
        var expected = new Fixed[world.Markets.Count];
        for (int e = 0; e < world.Establishments.Count; e++)
            for (int n = 0; n < networks.Count; n++)
                expected[Markets.RegionalMarket(world, e / Data.Buildings.Count, networks.Product[n])] +=
                    world.Scratch.NetworkOrder[e * networks.Count + n];
        int checkedMarkets = 0;
        for (int m = 0; m < world.Markets.RegionalCount; m++)
        {
            if (networks.IndexOf[m % Data.Products.Count] < 0)
                continue;
            Assert.Equal(expected[m], world.Markets.Demand[m]);
            if (expected[m] > Fixed.Zero)
                checkedMarkets++;
        }
        Assert.True(checkedMarkets > 0);
    }

    [Fact]
    public void NetworkShortage_LimitsTheNextDaysOutput()
    {
        // A steel mill draws electricity. With yesterday's electricity fill at half, it runs at
        // half and adds half as much steel to stock.
        Fixed Made(Fixed fill)
        {
            var world = SmallWorld();
            int e = Active(world, "steel_mill");
            Assert.True(e >= 0);
            int s = e / Data.Buildings.Count;
            world.Markets.FillRatio[Markets.RegionalMarket(world, s, Product("electricity"))] = fill;
            int line = Data.Buildings.LineStart[Building("steel_mill")];
            int row = s * Data.Lines.Count + line;
            world.Establishments.OutputStock[row] = Fixed.Zero;
            Production.Daily(world);
            return world.Establishments.OutputStock[row];
        }
        Fixed full = Made(Fixed.One), half = Made(Fixed.FromRatio(1, 2));
        Assert.True(full > Fixed.Zero);
        // Each generation's output truncates separately: allow a ten-thousandth.
        Assert.True(Fixed.Abs(full / 2 - half) <= full / 10_000, $"full {full}, half {half}");
    }

    [Fact]
    public void NetworkShortage_StillOrdersWhatTheInputsAllow()
    {
        // The order doesn't shrink with yesterday's fill, so a market that recovers is seen to.
        Fixed Ordered(Fixed fill)
        {
            var world = SmallWorld();
            int e = Active(world, "steel_mill");
            int s = e / Data.Buildings.Count;
            world.Markets.FillRatio[Markets.RegionalMarket(world, s, Product("electricity"))] = fill;
            Production.Daily(world);
            return world.Scratch.NetworkOrder[e * Data.Networks.Count + Data.Networks.IndexOf[Product("electricity")]];
        }
        Fixed full = Ordered(Fixed.One), quarter = Ordered(Fixed.FromRatio(1, 4));
        Assert.True(full > Fixed.Zero);
        Assert.True(Fixed.Abs(full - quarter) <= full / 10_000, $"full {full}, at a quarter's fill {quarter}");
    }

    [Fact]
    public void UnsoldNetworkOutput_IsLost()
    {
        var world = SmallWorld();
        int e = Active(world, "power_plant");
        Assert.True(e >= 0);
        int m = Markets.RegionalMarket(world, e / Data.Buildings.Count, Product("electricity"));
        world.Markets.StandInBase[m] = Fixed.Zero;
        Production.Daily(world);
        Markets.Daily(world);
        int b = Building("power_plant");
        for (int s = 0; s < world.States.Count; s++)
            for (int l = Data.Buildings.LineStart[b]; l < Data.Buildings.LineStart[b] + Data.Buildings.LineCount[b]; l++)
                Assert.Equal(Fixed.Zero, world.Establishments.OutputStock[s * Data.Lines.Count + l]);
    }

    [Fact]
    public void ElectricityPrice_MovesByItsGapRule()
    {
        // Electricity's daily rate is 5%: with demand twice supply (gap 1/2) the price rises 2.5%.
        var world = SmallWorld();
        int e = Active(world, "power_plant");
        int m = Markets.RegionalMarket(world, e / Data.Buildings.Count, Product("electricity"));
        Fixed before = world.Markets.Price[m];
        Production.Daily(world);
        world.Markets.StandInBase[m] = Fixed.Zero;
        Fixed supply = world.Markets.Supply[m];
        Assert.True(supply > Fixed.Zero);
        Fixed rest = world.Markets.Demand[m];
        // Push demand to about twice supply with the stand-in.
        world.Markets.StandInBase[m] = Fixed.Max(Fixed.Zero, supply * 2 - rest);
        Markets.Daily(world);
        Fixed d = world.Markets.Demand[m], s = world.Markets.Supply[m];
        Fixed gap = (d - s) / Fixed.Max(d, s);
        Fixed expected = Markets.GapRule(before, Markets.ReferenceBatchPrice(world, m), Data.Products.DailyRate[Product("electricity")], s, d);
        Assert.Equal(expected, world.Markets.Price[m]);
        Assert.True(world.Markets.Price[m] > before, $"gap {gap}");
    }
}
