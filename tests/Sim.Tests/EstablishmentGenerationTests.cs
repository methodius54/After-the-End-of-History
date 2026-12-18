using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Tests;

/// <summary>The test world's establishments and domestic sector corporations (M1.1).</summary>
public class EstablishmentGenerationTests
{
    private static readonly StaticData Data = TestData.Static;
    private static readonly SimState World = TestWorldGenerator.Generate(Data, seed: 2037);
    private static int Buildings => Data.Buildings.Count;
    private static int Lines => Data.Lines.Count;
    private static int Building(string id) => Array.IndexOf(Data.Buildings.Id, id);
    private static int Line(string id) => Array.IndexOf(Data.Lines.Id, id);

    private static Fixed LineRowCapital(int state, int line)
    {
        Fixed total = Fixed.Zero;
        for (int g = 0; g < DataCounts.GenerationsPerLine; g++)
            total += World.Establishments.Capital[(state * Lines + line) * DataCounts.GenerationsPerLine + g];
        return total;
    }

    private static Fixed Levels(int state, int line) =>
        LineRowCapital(state, line) / (Data.CapitalClasses.Kappa[Data.Lines.CapitalClass[line]]
            * Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear));

    [Fact]
    public void EveryStateHasARowForEveryBuildingAndLine()
    {
        Assert.Equal(World.States.Count * 53, World.Establishments.Count);
        Assert.Equal(World.States.Count * 68, World.Establishments.LineRowCount);
        Assert.Equal(World.NationCount * 53, World.Corporations.Count);
    }

    [Fact]
    public void EachEstablishment_IsOwnedByItsNationsDomesticSectorCorporation()
    {
        for (int s = 0; s < World.States.Count; s++)
            for (int b = 0; b < Buildings; b++)
            {
                int e = s * Buildings + b;
                int corporation = World.Establishments.Owner[e * EstablishmentStore.MaxOwners];
                Assert.Equal(World.States.Owner[s] * Buildings + b, corporation);
                Assert.Equal(World.States.Owner[s], World.Corporations.HomeNation[corporation]);
                Assert.Equal(Fixed.One, World.Establishments.OwnerShare[e * EstablishmentStore.MaxOwners]);
            }
    }

    [Theory]
    [InlineData("residential_housing/main")]
    [InlineData("government_office/main")]
    [InlineData("retail_hub/main")]
    public void EveryStateHas_HousingGovernmentAndRetail(string line)
    {
        for (int s = 0; s < World.States.Count; s++)
            Assert.True(LineRowCapital(s, Line(line)) > Fixed.Zero, $"state {s} has no {line}");
    }

    [Fact]
    public void ExtractionIsPresentInSomeStatesOnly()
    {
        int withOil = 0;
        for (int s = 0; s < World.States.Count; s++)
            if (LineRowCapital(s, Line("oil_field/main")) > Fixed.Zero)
                withOil++;
        Assert.InRange(withOil * 100 / World.States.Count, 25, 45); // 35% by config
    }

    [Fact]
    public void CapitalSitsInTheBaseGeneration()
    {
        for (int row = 0; row < World.Establishments.LineRowCount; row++)
        {
            int line = row % Lines;
            for (int g = 0; g < DataCounts.GenerationsPerLine; g++)
            {
                Fixed capital = World.Establishments.Capital[row * DataCounts.GenerationsPerLine + g];
                bool isBase = g < Data.Lines.GenerationCount[line] && Data.Generations.IsBase[Data.Lines.GenerationStart[line] + g];
                if (!isBase)
                    Assert.Equal(Fixed.Zero, capital);
            }
        }
    }

    [Fact]
    public void WorldCapacity_IsAPlausibleSize()
    {
        // Calibrated (step 3.0, SG-025) to employ ~90% of the labour force: about 470,000 levels,
        // $450tn of output and $280tn of value added a year. Richer than the real 2037 world
        // ($150–200tn of GDP), because the recipes produce about twice today's value added per worker.
        Fixed levels = Fixed.Zero;
        for (int s = 0; s < World.States.Count; s++)
            for (int l = 0; l < Lines; l++)
                levels += Levels(s, l);
        Assert.InRange(levels.ToLongTruncated(), 350_000, 600_000);
    }

    [Fact]
    public void HousingCapitalUsesItsKappa()
    {
        // κ = 20 for housing: a level of housing needs 20,000,000 money units ($20bn) of capital.
        Assert.Equal(Fixed.FromInt(20), Data.CapitalClasses.Kappa[Data.Lines.CapitalClass[Line("residential_housing/main")]]);
        int s = 3;
        Fixed levels = Levels(s, Line("residential_housing/main"));
        Assert.True(levels > Fixed.Zero && levels < Fixed.FromInt(1_000));
    }

    [Fact]
    public void Automation_IsThe2037BaseForMajors_AllAsDisplacement()
    {
        int farm = Building("farm");
        for (int s = 0; s < World.States.Count; s++)
        {
            int nation = World.States.Owner[s];
            int e = s * Buildings + farm;
            Assert.Equal(Fixed.Zero, World.Establishments.AutomationAugmentation[e]);
            if (nation < DataCounts.Majors)
                Assert.Equal(Data.Lines.BaseAutomation2037[Line("farm/main") * DataCounts.Majors + nation],
                    World.Establishments.AutomationDisplacement[e]);
        }
        int us = Array.IndexOf(World.States.Owner, (int)Major.UnitedStates);
        Assert.Equal(Fixed.FromRatio(75, 100), World.Establishments.AutomationDisplacement[us * Buildings + farm]);
    }

    [Fact]
    public void MultiLineBuildings_AverageTheirLinesAutomation()
    {
        int metal = Building("metal_mine");
        int us = Array.IndexOf(World.States.Owner, (int)Major.UnitedStates);
        Fixed expected = Fixed.Zero;
        for (int l = Data.Buildings.LineStart[metal]; l < Data.Buildings.LineStart[metal] + Data.Buildings.LineCount[metal]; l++)
            expected += Data.Lines.BaseAutomation2037[l * DataCounts.Majors + (int)Major.UnitedStates];
        Assert.Equal(expected / Fixed.FromInt(Data.Buildings.LineCount[metal]),
            World.Establishments.AutomationDisplacement[us * Buildings + metal]);
    }

    [Fact]
    public void EveryRegion_MakesWhatItsEstablishmentsUse()
    {
        // No trade until M8, so each region must cover its own industries' use of every good and
        // network, at the utilisation staffing actually reached.
        int products = Data.Products.Count;
        var supply = new Fixed[World.Regions.Count * products];
        var use = new Fixed[World.Regions.Count * products];
        TestWorldGenerator.RegionalFlows(World, supply, use, new Fixed[products]);
        int checkedCells = 0;
        for (int r = 0; r < World.Regions.Count; r++)
        {
            for (int p = 0; p < products; p++)
            {
                int cell = r * products + p;
                if (!TestWorldGenerator.IsRegionalProduct(Data.Products, p) || use[cell] == Fixed.Zero)
                    continue;
                checkedCells++;
                Assert.True(supply[cell] >= use[cell],
                    $"region {r} makes {supply[cell]} {Data.Products.Id[p]} a day but uses {use[cell]}");
            }
        }
        Assert.True(checkedCells > 26 * 30, $"only {checkedCells} region × product cells have any use");
    }

    [Fact]
    public void Corporations_StartWithWorkingCash()
    {
        Assert.All(World.Corporations.Cash, cash => Assert.True(cash >= Fixed.Zero));
        int housing = World.States.Owner[0] * Buildings + Building("residential_housing");
        Assert.True(World.Corporations.Cash[housing] > Fixed.Zero);
    }
}
