using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Stores;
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
    public void NetworkTable_ListsTheThreeNetworks_AndWhoMakesThem()
    {
        var networks = Data.Networks;
        Assert.Equal(3, networks.Count);
        int electricity = networks.IndexOf[Product("electricity")];
        int compute = networks.IndexOf[Product("compute")];
        int telecoms = networks.IndexOf[Product("telecoms")];
        Assert.True(electricity >= 0 && compute >= 0 && telecoms >= 0);
        Assert.Equal(1 << electricity, networks.BuildingMakes[Building("power_plant")]);
        Assert.Equal(1 << compute, networks.BuildingMakes[Building("data_centre")]);
        Assert.Equal(1 << telecoms, networks.BuildingMakes[Building("telecoms_operator")]);
        Assert.Equal(0, networks.BuildingMakes[Building("steel_mill")]);
        Assert.Equal(-1, networks.IndexOf[Product("steel")]);
    }

    private static int Electricity => Data.Networks.IndexOf[Product("electricity")];

    /// <summary>Makes the electricity market of the state's region short: the stand-in asks for <paramref name="times"/> × supply.</summary>
    private static int MakeElectricityShort(SimState world, int stateId, int times)
    {
        int m = Markets.RegionalMarket(world, stateId, Product("electricity"));
        var probe = TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });
        Production.Daily(probe);
        world.Markets.StandInBase[m] = probe.Markets.Supply[m] * times;
        return m;
    }

    private static Fixed LineOutput(SimState world, int e)
    {
        int s = e / Data.Buildings.Count, b = e % Data.Buildings.Count;
        Fixed made = Fixed.Zero;
        for (int l = Data.Buildings.LineStart[b]; l < Data.Buildings.LineStart[b] + Data.Buildings.LineCount[b]; l++)
            made += world.Establishments.OutputStock[s * Data.Lines.Count + l];
        return made;
    }

    private static void ClearOutputStock(SimState world) => Array.Clear(world.Establishments.OutputStock);

    [Fact]
    public void NetworkOrders_AndTheStandIn_AreTheDemandInTheirMarkets()
    {
        // Production orders the networks and AllocateNetworks adds the stand-in: demand is the
        // establishments' orders (firm spot) plus the stand-in (pops, SG-012).
        var world = SmallWorld();
        Production.Daily(world);
        int checkedMarkets = 0;
        for (int m = 0; m < world.Markets.RegionalCount; m++)
        {
            if (!Markets.IsNetworkMarket(world, m))
                continue;
            Fixed firms = world.Markets.DemandByClass[m * MarketStore.BuyerClasses + (int)BuyerClass.FirmSpot];
            Fixed standIn = world.Markets.DemandByClass[m * MarketStore.BuyerClasses + (int)BuyerClass.Pops];
            Assert.Equal(firms + standIn, world.Markets.Demand[m]);
            Assert.Equal(Markets.StandInDemand(world, m), standIn);
            if (firms > Fixed.Zero)
                checkedMarkets++;
        }
        Assert.True(checkedMarkets > 0);
    }

    [Fact]
    public void Shortage_LimitsOutputTheSameDay_AndGrantsAddUpToSupply()
    {
        var world = SmallWorld();
        int e = Active(world, "steel_mill");
        int s = e / Data.Buildings.Count;
        ClearOutputStock(world);
        Production.Daily(world);
        Fixed full = LineOutput(world, e);

        world = SmallWorld();
        int m = MakeElectricityShort(world, s, 3);
        ClearOutputStock(world);
        Production.Daily(world);
        Fixed limited = LineOutput(world, e);
        Assert.True(world.Markets.Demand[m] > world.Markets.Supply[m]);
        Assert.True(limited < full * Fixed.FromRatio(9, 10), $"full {full}, short {limited}");

        // Every unit offered goes to someone: establishments' grants plus the stand-in's.
        Fixed granted = world.Scratch.StandInGrant[m];
        for (int x = 0; x < world.Establishments.Count; x++)
            if (Markets.RegionalMarket(world, x / Data.Buildings.Count, Product("electricity")) == m)
                granted += world.Scratch.NetworkGrant[x * Data.Networks.Count + Electricity];
        Assert.Equal(world.Markets.Supply[m], granted);
    }

    [Fact]
    public void Shortage_StateGuidedNations_ServeThePriorityListFirst()
    {
        // Find a state-guided state with an active priority establishment and an active other
        // one, both drawing electricity; make its region's electricity a little short.
        var world = SmallWorld();
        int priorityE = -1, otherE = -1, stateId = -1;
        for (int s = 0; s < world.States.Count && stateId < 0; s++)
        {
            int nation = world.States.Owner[s];
            if (world.Nations.Regime[nation] == AllocationRegime.Market)
                continue;
            int p = -1, o = -1;
            for (int b = 0; b < Data.Buildings.Count; b++)
            {
                int e = s * Data.Buildings.Count + b;
                if (Data.Networks.BuildingMakes[b] != 0 || Production.Utilisation(world, e) <= Fixed.Zero)
                    continue;
                if (world.Nations.Priority[nation * Data.Buildings.Count + b] != 0) p = p < 0 ? e : p;
                else o = o < 0 ? e : o;
            }
            if (p >= 0 && o >= 0) { priorityE = p; otherE = o; stateId = s; }
        }
        Assert.True(stateId >= 0, "no state-guided state with both kinds of establishment");
        int m = MakeElectricityShort(world, stateId, 1);
        Production.Daily(world);
        Assert.True(world.Markets.Demand[m] > world.Markets.Supply[m]);
        int ip = priorityE * Data.Networks.Count + Electricity, io = otherE * Data.Networks.Count + Electricity;
        // The priority establishment drew all it ordered; the other was cut.
        var reference = SmallWorld();
        Production.Daily(reference);
        Assert.Equal(reference.Scratch.NetworkOrder[ip], world.Scratch.NetworkOrder[ip]);
        Assert.True(world.Scratch.NetworkOrder[io] < reference.Scratch.NetworkOrder[io]);
    }

    [Fact]
    public void PowerPlants_AreNotHeldBackByAnElectricityShortage()
    {
        var world = SmallWorld();
        int e = Active(world, "power_plant");
        int s = e / Data.Buildings.Count;
        ClearOutputStock(world);
        Production.Daily(world);
        Fixed full = LineOutput(world, e);

        world = SmallWorld();
        MakeElectricityShort(world, s, 3);
        ClearOutputStock(world);
        Production.Daily(world);
        Assert.True(full > Fixed.Zero);
        Assert.Equal(full, LineOutput(world, e));
    }

    [Fact]
    public void NoAutomation_OrdersNoCompute()
    {
        var world = SmallWorld();
        int e = Active(world, "steel_mill");
        world.Establishments.AutomationDisplacement[e] = Fixed.Zero;
        world.Establishments.AutomationAugmentation[e] = Fixed.Zero;
        Production.Daily(world);
        Assert.Equal(Fixed.Zero, world.Scratch.NetworkOrder[e * Data.Networks.Count + Data.Networks.IndexOf[Product("compute")]]);
        Assert.True(world.Scratch.NetworkOrder[e * Data.Networks.Count + Electricity] > Fixed.Zero);
    }

    [Fact]
    public void Settlement_PaysForNetworksDrawn_MoneyConserved()
    {
        // With electricity short, what establishments drew plus the stand-in's grant is all the
        // supply, give or take truncation, and never more.
        var world = SmallWorld();
        int e = Active(world, "steel_mill");
        int m = MakeElectricityShort(world, e / Data.Buildings.Count, 2);
        Production.Daily(world);
        Fixed taken = world.Scratch.StandInGrant[m];
        for (int x = 0; x < world.Establishments.Count; x++)
            if (Markets.RegionalMarket(world, x / Data.Buildings.Count, Product("electricity")) == m)
                taken += world.Scratch.NetworkOrder[x * Data.Networks.Count + Electricity];
        Markets.Daily(world);
        Assert.True(taken <= world.Markets.Supply[m]);
        Assert.True(taken > world.Markets.Supply[m] * Fixed.FromRatio(99, 100));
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
        // Electricity's daily rate is 5%: short, its price rises by the gap rule on today's
        // supply and demand (the stand-in included).
        var world = SmallWorld();
        int e = Active(world, "power_plant");
        int m = MakeElectricityShort(world, e / Data.Buildings.Count, 2);
        Fixed before = world.Markets.Price[m];
        Production.Daily(world);
        Fixed d = world.Markets.Demand[m], s = world.Markets.Supply[m];
        Markets.Daily(world);
        Fixed expected = Markets.GapRule(before, Markets.ReferenceBatchPrice(world, m), Data.Products.DailyRate[Product("electricity")], s, d);
        Assert.Equal(expected, world.Markets.Price[m]);
        Assert.True(world.Markets.Price[m] > before);
    }
}
