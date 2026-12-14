using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>
/// Daily production checked by hand against the Phase 1 spec: Appendix B (recipes), Appendix C
/// (upkeep, robots), section 5.3 (automation's running costs) and 8.4 (wages). The M1 exit check.
/// </summary>
public class ProductionTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Line(string id) => Array.IndexOf(Data.Lines.Id, id);
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static Fixed F(string text) => Sim.Scenario.FixedParser.TryParse(text, out var v, out _) ? v : throw new FormatException(text);

    /// <summary>A small world whose state 0 has only <paramref name="line"/>, at <paramref name="levels"/> levels in <paramref name="slot"/>.</summary>
    private static (SimState World, int Establishment) OneLine(string line, Fixed levels, Fixed ad, Fixed ag, int slot = -1,
        bool keepNetworks = false)
    {
        var world = TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 10 });
        // Only this line runs. With keepNetworks, so do the network producers (power plants, data
        // centres, telecom operators), with plenty of input stock so networks are never short:
        // Production.Daily runs nothing on a network it can't get.
        var est0 = world.Establishments;
        for (int row = 0; row < world.States.Count * Data.Lines.Count; row++)
        {
            if (keepNetworks && Data.Networks.BuildingMakes[Data.Lines.Building[row % Data.Lines.Count]] != 0)
                continue;
            Array.Clear(est0.Capital, row * DataCounts.GenerationsPerLine, DataCounts.GenerationsPerLine);
        }
        if (keepNetworks)
            for (int st = 0; st < world.States.Count; st++)
                for (int b = 0; b < Data.Buildings.Count; b++)
                    if (Data.Networks.BuildingMakes[b] != 0)
                        FillInputStock(world, st * Data.Buildings.Count + b);
        int l = Line(line);
        if (slot < 0)
            for (slot = 0; !Data.Generations.IsBase[Data.Lines.GenerationStart[l] + slot]; slot++) { }
        world.Establishments.Capital[l * DataCounts.GenerationsPerLine + slot] =
            levels * Data.CapitalClasses.Kappa[Data.Lines.CapitalClass[l]] * Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);
        int e = Data.Lines.Building[l]; // state 0
        world.Establishments.AutomationDisplacement[e] = ad;
        world.Establishments.AutomationAugmentation[e] = ag;
        for (int s = 0; s < world.States.Count; s++)
            Staffing.WeeklyState(world, s);
        return (world, e);
    }

    private static (Fixed Value, Fixed[] Flows) Run(SimState world, int e, Fixed? utilisation = null)
    {
        var flows = new Fixed[Data.Products.Count];
        Fixed value = Production.RunEstablishment(world, e, utilisation ?? Production.Utilisation(world, e), flows);
        return (value, flows);
    }

    private static void AssertNear(Fixed expected, Fixed actual, string what)
    {
        // Each product of two fixed-point numbers truncates at 0.0001; allow a few steps.
        Assert.True(Fixed.Abs(expected - actual) <= Fixed.FromRaw(10), $"{what}: expected {expected}, got {actual}");
    }

    [Fact]
    public void Daily_ListsTheEstablishmentsThatArentIdle_InAscendingOrder()
    {
        // Markets and Services walk this list instead of every establishment.
        var world = TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 200 });
        Production.Daily(world);
        int listed = 0;
        for (int e = 0; e < world.Establishments.Count; e++)
        {
            Fixed utilisation = Production.Utilisation(world, e);
            Assert.Equal(utilisation, world.Scratch.Utilisation[e]);
            if (utilisation < Fixed.Zero)
                continue;
            Assert.Equal(e, world.Scratch.Active[listed]);
            listed++;
        }
        Assert.Equal(listed, world.Scratch.ActiveCount);
        Assert.True(listed > 0 && listed < world.Establishments.Count); // the test world has both
    }

    [Fact]
    public void OneUnautomatedFarmLevel_MatchesAppendixB()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero);
        var (value, flows) = Run(world, e);

        Assert.Equal(F("9132"), flows[Product("grain")]);
        Assert.Equal(-F("731"), flows[Product("fertiliser")]);
        Assert.Equal(-F("274"), flows[Product("refined_fuel")]);
        Assert.Equal(-F("36.5"), flows[Product("chemicals")]);
        Assert.Equal(-F("110"), flows[Product("business_services")]);
        Assert.Equal(-F("183"), flows[Product("electricity")]);       // 183 MWh at a = 0
        Assert.Equal(-F("27"), flows[Product("machinery")]);          // upkeep at 0%
        Assert.Equal(Fixed.Zero, flows[Product("compute")]);
        Assert.Equal(Fixed.Zero, flows[Product("robots")]);

        // 9,132 t × 0.3 − (731 × 0.55 + 274 × 0.14 + 36.5 × 1.4 + 110 × 1) − 183 × 0.1 − 27 × 1
        AssertNear(F("2092.79"), value, "net value");
    }

    [Fact]
    public void FullyDisplacedFarm_PaysAutomationsRunningCosts()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.One, Fixed.Zero);
        var (_, flows) = Run(world, e);

        Assert.Equal(F("9132"), flows[Product("grain")]);              // displacement doesn't add output
        AssertNear(-F("237.9"), flows[Product("electricity")], "electricity"); // 183 × 1.3
        AssertNear(-F("6.849"), flows[Product("compute")], "compute");          // 2,739.6 × 0.5% ÷ 2 per unit
        Assert.Equal(-F("329"), flows[Product("machinery")]);         // upkeep at 100%
        AssertNear(-F("0.91"), flows[Product("robots")], "robots");             // 0.91 × max(0, 2 − 1)
    }

    [Fact]
    public void Augmentation_RaisesOutputAndInputsTogether()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, F("0.5"));
        var (_, flows) = Run(world, e);

        Assert.Equal(F("13698"), flows[Product("grain")]);             // × (1 + 0.5)
        Assert.Equal(-F("1096.5"), flows[Product("fertiliser")]);
        AssertNear(-F("210.45"), flows[Product("electricity")], "electricity"); // 183 × (1 + 0.3 × 0.5)
        Assert.Equal(-F("178"), flows[Product("machinery")]);          // 27 + (329 − 27) × 0.5
        Assert.Equal(Fixed.Zero, flows[Product("robots")]);            // 2a − 1 = 0
    }

    [Fact]
    public void HalfStaffed_ProducesHalf_ButPaysFullUpkeep()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero);
        var (_, flows) = Run(world, e, F("0.5"));
        Assert.Equal(F("4566"), flows[Product("grain")]);
        Assert.Equal(-F("91.5"), flows[Product("electricity")]);
        Assert.Equal(-F("27"), flows[Product("machinery")]);
    }

    [Fact]
    public void Utilisation_IsTheScarcestOccupation()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero);
        Assert.Equal(Fixed.One, Production.Utilisation(world, e));
        world.Establishments.Staff[e * DataCounts.Occupations + (int)Occupation.Professionals] = 1_250; // of 5,000
        world.Establishments.Staff[e * DataCounts.Occupations + (int)Occupation.Farmers] = 120_000;     // of 240,000
        Assert.Equal(F("0.25"), Production.Utilisation(world, e));
    }

    [Fact]
    public void IdleEstablishment_HasNoUtilisation()
    {
        var (world, _) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero);
        int refinery = Array.IndexOf(Data.Buildings.Id, "refinery");
        Assert.True(Production.Utilisation(world, refinery) < Fixed.Zero);
    }

    [Fact]
    public void DataCentreElectricity_DoesNotRiseWithAutomation()
    {
        var (world, e) = OneLine("data_centre/main", Fixed.One, Fixed.One, Fixed.Zero);
        var (_, flows) = Run(world, e);
        int g = Data.Lines.GenerationStart[Line("data_centre/main")];
        Assert.Equal(-Data.Recipes.ElectricityAt0[g], flows[Product("electricity")]);
    }

    [Fact]
    public void CognitiveLines_SpendThreePercentOnCompute()
    {
        var (world, e) = OneLine("business_services_office/main", Fixed.One, Fixed.One, Fixed.Zero);
        var (_, flows) = Run(world, e);
        int l = Line("business_services_office/main");
        Fixed outputValue = Data.Lines.OutputQty[l] * Data.Products.ReferencePrice[Data.Lines.Output[l]];
        AssertNear(-(outputValue * F("0.03") / Data.Products.ReferencePrice[Product("compute")]), flows[Product("compute")], "compute");
    }

    [Fact]
    public void LegacyGeneration_UsesItsRecipeAndCeiling()
    {
        // Legacy integrated steel: iron ore × 1.15, automation capped at 0.5.
        var (world, e) = OneLine("steel_mill/blast_furnace", Fixed.One, Fixed.One, Fixed.Zero, slot: 0);
        var (_, flows) = Run(world, e);
        int g = Data.Lines.GenerationStart[Line("steel_mill/blast_furnace")];
        Fixed ore = Fixed.Zero;
        for (int i = Data.Recipes.InputStart[g]; i < Data.Recipes.InputStart[g] + Data.Recipes.InputCount[g]; i++)
            if (Data.Recipes.InputProduct[i] == Product("iron_ore"))
                ore = Data.Recipes.InputQty[i];
        Assert.Equal(-ore, flows[Product("iron_ore")]);
        Assert.Equal(Fixed.Zero, flows[Product("robots")]); // a = 0.5, so 2a − 1 = 0
        AssertNear(-(Data.Recipes.ElectricityAt0[g] * F("1.15")), flows[Product("electricity")], "electricity");
    }

    [Fact]
    public void EveryLine_OneBaseLevel_ProducesItsRecipe()
    {
        for (int l = 0; l < Data.Lines.Count; l++)
        {
            var (world, e) = OneLine(Data.Lines.Id[l], Fixed.One, Fixed.Zero, Fixed.Zero);
            var (_, flows) = Run(world, e, Fixed.One);
            int output = Data.Lines.Output[l];
            int g = Data.Lines.GenerationStart[l];
            while (!Data.Generations.IsBase[g]) g++;
            // Flows are net: add back running costs paid in the line's own output (a machinery
            // works' machinery upkeep, a power plant's own electricity draw).
            Fixed made = flows[output];
            if (Data.Lines.UpkeepProduct[l] == output) made += Data.Recipes.UpkeepAt0[g];
            if (output == Product("electricity")) made += Data.Recipes.ElectricityAt0[g];
            Assert.Equal(Data.Recipes.OutputQty[g], made);
            // At reference prices every line's base level makes about 2,740 money units a day.
            Fixed outputValue = made * Data.Products.ReferencePrice[output];
            Assert.InRange(outputValue.ToLongTruncated(), 2_712, 2_768);
        }
    }

    [Fact]
    public void Wages_AreStaffTimesWageOver360_WithTheAugmentationPremium()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero);
        Fixed yearly = Fixed.Zero;
        for (int o = 0; o < DataCounts.Occupations; o++)
            yearly += world.States.Wage[o] * world.Establishments.Staff[e * DataCounts.Occupations + o];
        Assert.Equal(yearly / 360, Production.DailyWages(world, e));

        world.Establishments.AutomationAugmentation[e] = F("0.4");
        Assert.Equal(yearly * F("1.2") / 360, Production.DailyWages(world, e));
    }

    [Fact]
    public void Daily_PostsNonMarketProfitToOwnersByShare()
    {
        // Goods and networks are bought and sold in Markets.Daily, services in Services.Daily;
        // Production.Daily posts only wages. Only this establishment (and the network producers) run.
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero, keepNetworks: true);
        FillInputStock(world, e);
        int a = world.Establishments.Owner[e * EstablishmentStore.MaxOwners];
        int b = a + 1; // another corporation of the same nation
        world.Establishments.Owner[e * EstablishmentStore.MaxOwners + 1] = b;
        world.Establishments.OwnerShare[e * EstablishmentStore.MaxOwners] = F("0.75");
        world.Establishments.OwnerShare[e * EstablishmentStore.MaxOwners + 1] = F("0.25");
        Fixed cashA = world.Corporations.Cash[a], cashB = world.Corporations.Cash[b];

        var (_, flows) = Run(world, e);
        Fixed profit = -Production.DailyWages(world, e);
        for (int p = 0; p < Data.Products.Count; p++)
            if (!StockSlotTable.IsStockable(Data.Products, p) && Data.Products.Kind[p] == ProductKind.Good)
                profit += flows[p] * Data.Products.ReferencePrice[p];
        Production.Daily(world);

        AssertNear(cashA + profit * F("0.75"), world.Corporations.Cash[a], "owner A");
        AssertNear(cashB + profit * F("0.25"), world.Corporations.Cash[b], "owner B");
    }

    /// <summary>Gives the establishment far more input stock than it can use in a day.</summary>
    private static void FillInputStock(SimState world, int e)
    {
        int b = e % Data.Buildings.Count, s = e / Data.Buildings.Count;
        var slots = Data.StockSlots;
        for (int k = 0; k < slots.BuildingCount[b]; k++)
            world.Establishments.InputStock[s * slots.TotalSlots + slots.BuildingStart[b] + k] = Fixed.FromInt(1_000_000);
    }

    [Fact]
    public void ShortInputs_LimitOutput_AndUpkeepDoesNot()
    {
        var (world, e) = OneLine("farm/main", Fixed.One, Fixed.Zero, Fixed.Zero, keepNetworks: true);
        FillInputStock(world, e);
        int slotStart = Data.StockSlots.BuildingStart[e % Data.Buildings.Count];
        int fertiliser = Array.IndexOf(Data.StockSlots.SlotProduct, Product("fertiliser"), slotStart); // absolute index; state 0
        int machinery = Array.IndexOf(Data.StockSlots.SlotProduct, Product("machinery"), slotStart);
        world.Establishments.InputStock[fertiliser] = F("365.5"); // half a day's 731 t
        world.Establishments.InputStock[machinery] = Fixed.Zero;   // no upkeep: wear (M4), not output
        int row = Line("farm/main"); // state 0's line row
        Fixed before = world.Establishments.OutputStock[row];

        Production.Daily(world);

        AssertNear(F("4566"), world.Establishments.OutputStock[row] - before, "half of 9,132 t grain");
        Assert.Equal(Fixed.Zero, world.Establishments.InputStock[fertiliser]);
        // It orders back towards 10 days' stock: a day's use plus a tenth of the gap.
        Fixed daily = F("731");
        AssertNear(daily + (daily * Production.InputStockDays - F("365.5")) / Production.StockAdjustmentDays,
            world.Scratch.Order[fertiliser], "fertiliser order");
    }

    [Fact]
    public void IdleEstablishments_LeaveCashAlone()
    {
        var world = TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 10 });
        Array.Clear(world.Establishments.Capital);
        for (int s = 0; s < world.States.Count; s++)
            Staffing.WeeklyState(world, s);
        var before = (Fixed[])world.Corporations.Cash.Clone();
        Production.Daily(world);
        Assert.Equal(before, world.Corporations.Cash);
    }

    [Fact]
    public void OneYear_StaysInRange()
    {
        var world = TestWorldGenerator.Generate(Data, 11, new TestWorldConfig { ProvinceCount = 60 });
        for (int t = 0; t < SimCalendar.TicksPerYear; t++)
            SimTick.Run(world);

        Assert.Null(SimStateLayout.FindProblem(world)); // staff within targets, nothing negative
        long targets = 0, staff = 0;
        for (int k = 0; k < world.Establishments.Staff.Length; k++)
        {
            targets += world.Establishments.StaffTarget[k];
            staff += world.Establishments.Staff[k];
        }
        Assert.True(staff * 100 / targets >= 90);
        // A year's profit stays far inside Fixed's range (about 9 × 10^14 money units).
        Assert.All(world.Corporations.Cash, cash => Assert.True(Fixed.Abs(cash) < Fixed.FromInt(1_000_000_000_000)));
    }
}
