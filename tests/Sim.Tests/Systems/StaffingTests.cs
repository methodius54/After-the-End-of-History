using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>
/// Resolved generation recipes and the weekly staffing job, checked by hand against the Phase 1
/// spec's Appendix B (recipes, generations) and Appendix C (staffing).
/// </summary>
public class StaffingTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Line(string id) => Array.IndexOf(Data.Lines.Id, id);
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Building(string id) => Array.IndexOf(Data.Buildings.Id, id);
    private static Fixed F(string text) => Sim.Scenario.FixedParser.TryParse(text, out var v, out _) ? v : throw new FormatException(text);
    private static int Gen(string line, int number) => Data.Lines.GenerationStart[Line(line)] + number - 1;

    private static Dictionary<string, Fixed> Inputs(int g)
    {
        var r = Data.Recipes;
        var result = new Dictionary<string, Fixed>();
        for (int i = r.InputStart[g]; i < r.InputStart[g] + r.InputCount[g]; i++)
            result.Add(Data.Products.Id[r.InputProduct[i]], r.InputQty[i]);
        return result;
    }

    // ---- Resolved recipes (Appendix B generations table) ----

    [Fact]
    public void BaseGeneration_IsTheLinesRecipe()
    {
        int g = Gen("farm/main", 1);
        Assert.Equal(F("9132"), Data.Recipes.OutputQty[g]);
        Assert.Equal(F("250000"), Data.Recipes.StaffAt0[g]);
        Assert.Equal(F("183"), Data.Recipes.ElectricityAt0[g]);
        Assert.Equal(F("731"), Inputs(g)["fertiliser"]);
        Assert.Equal(Fixed.One, Data.Recipes.ComputeMultiplier[g]);
    }

    [Fact]
    public void LegacySteel_HasMoreOreAndStaff()
    {
        int g = Gen("steel_mill/blast_furnace", 1);
        int line = Line("steel_mill/blast_furnace");
        var baseInputs = new Dictionary<string, Fixed>();
        for (int i = Data.Lines.InputStart[line]; i < Data.Lines.InputStart[line] + Data.Lines.InputCount[line]; i++)
            baseInputs.Add(Data.Products.Id[Data.Lines.InputProduct[i]], Data.Lines.InputQty[i]);

        Assert.Equal(baseInputs["iron_ore"] * F("1.15"), Inputs(g)["iron_ore"]);
        Assert.Equal(baseInputs["business_services"], Inputs(g)["business_services"]);
        Assert.Equal(Data.Lines.StaffAt0[line] * F("1.3"), Data.Recipes.StaffAt0[g]);
        Assert.Equal(Data.Lines.StaffAt100[line] * F("1.3"), Data.Recipes.StaffAt100[g]);
    }

    [Fact]
    public void HydrogenSteel_DropsGasAndSetsElectricity()
    {
        int g = Gen("steel_mill/direct_reduction", 3);
        Assert.False(Inputs(g).ContainsKey("natural_gas"));
        Assert.Equal(F("10094"), Data.Recipes.ElectricityAt0[g]);
    }

    [Fact]
    public void CarsGenerationOne_IsAnIceCar()
    {
        var inputs = Inputs(Gen("vehicle_plant/cars", 1));
        Assert.False(inputs.ContainsKey("batteries"));
        Assert.False(inputs.ContainsKey("magnets"));
        Assert.Equal(F("102.75"), inputs["machinery"]); // added: the base recipe has no machinery
        Assert.Equal(F("2.74") * F("0.4"), inputs["copper"]);
    }

    [Fact]
    public void CarsGenerationThree_UsesMoreChipsAndCompute()
    {
        int g = Gen("vehicle_plant/cars", 3);
        Assert.Equal(F("0.685") * F("5"), Inputs(g)["advanced_chips"]);
        Assert.Equal(F("3"), Data.Recipes.ComputeMultiplier[g]);
        Assert.Equal(Data.Lines.OutputQty[Line("vehicle_plant/cars")] * F("1.2"), Data.Recipes.OutputQty[g]);
    }

    [Fact]
    public void SolarGenerationTwo_ScalesEveryInputButBusinessServices()
    {
        var inputs = Inputs(Gen("power_plant/solar", 2));
        Assert.Equal(F("158") * F("0.75"), inputs["glass"]);
        Assert.Equal(F("82.2"), inputs["business_services"]);
    }

    [Fact]
    public void LegacyFab_ScalesUpkeepAndRobots()
    {
        int g = Gen("advanced_fab/main", 1);
        int line = Line("advanced_fab/main");
        Assert.Equal(Data.Lines.UpkeepAt0[line] * F("1.3"), Data.Recipes.UpkeepAt0[g]);
        Assert.Equal(Data.Lines.UpkeepAt100[line] * F("1.3"), Data.Recipes.UpkeepAt100[g]);
        Assert.Equal(Data.Lines.RobotsAt100[line] * F("1.3"), Data.Recipes.RobotsAt100[g]);
        Assert.Equal(Data.Lines.OutputQty[line] * F("0.6"), Data.Recipes.OutputQty[g]);
    }

    // ---- Staff per level (spec 5.3, Appendix C) ----

    [Fact]
    public void StaffPerLevel_IsExactAtTheEnds()
    {
        int g = Gen("farm/main", 1);
        Assert.Equal(F("250000"), Staffing.StaffPerLevel(Data.Recipes, g, Fixed.Zero));
        Assert.Equal(F("1000"), Staffing.StaffPerLevel(Data.Recipes, g, Fixed.One));
    }

    [Theory]
    [InlineData("0.75", 3976.35)] // US farms in 2037: 250,000 × 0.004^0.75
    [InlineData("0.24", 66_440.0)] // China: 250,000 × 0.004^0.24
    [InlineData("0.5", 15_811.4)]
    public void StaffPerLevel_FollowsTheSpecFormula(string ad, double expected)
    {
        long people = Staffing.StaffPerLevel(Data.Recipes, Gen("farm/main", 1), F(ad)).ToLongTruncated();
        Assert.InRange(people, (long)(expected * 0.999), (long)(expected * 1.001));
    }

    [Fact]
    public void Ceiling_ShrinksBothAutomationsInProportion()
    {
        Assert.Equal(F("0.4"), Staffing.ClampedDisplacement(F("0.4"), F("0.1"), F("0.85")));
        // 0.6 + 0.2 = 0.8 over a 0.5 ceiling: a_d becomes 0.6 × 0.5 / 0.8 = 0.375.
        Assert.Equal(F("0.375"), Staffing.ClampedDisplacement(F("0.6"), F("0.2"), F("0.5")));
    }

    // ---- The weekly job on a small world ----

    /// <summary>A small world with every line row empty, then one line given exactly <paramref name="levels"/> levels.</summary>
    private static SimState WorldWithOneLine(string line, int slot, Fixed levels, Fixed ad, Fixed ag, int state = 0)
    {
        var world = TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 10 });
        Array.Clear(world.Establishments.Capital);
        int l = Line(line);
        Fixed capital = levels * Data.CapitalClasses.Kappa[Data.Lines.CapitalClass[l]] * Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);
        world.Establishments.Capital[(state * Data.Lines.Count + l) * DataCounts.GenerationsPerLine + slot] = capital;
        int e = state * Data.Buildings.Count + Data.Lines.Building[l];
        world.Establishments.AutomationDisplacement[e] = ad;
        world.Establishments.AutomationAugmentation[e] = ag;
        return world;
    }

    private static int Target(SimState world, string building, Occupation o, int state = 0) =>
        world.Establishments.StaffTarget[(state * Data.Buildings.Count + Building(building)) * DataCounts.Occupations + (int)o];

    private static int Staff(SimState world, string building, Occupation o, int state = 0) =>
        world.Establishments.Staff[(state * Data.Buildings.Count + Building(building)) * DataCounts.Occupations + (int)o];

    [Fact]
    public void OneFarmLevelUnautomated_WantsAppendixCsStaffAndMix()
    {
        var world = WorldWithOneLine("farm/main", 0, Fixed.One, Fixed.Zero, Fixed.Zero);
        Staffing.WeeklyState(world, 0);
        // 250,000 staff, mix F96 S2 P2.
        Assert.Equal(240_000, Target(world, "farm", Occupation.Farmers));
        Assert.Equal(5_000, Target(world, "farm", Occupation.Skilled));
        Assert.Equal(5_000, Target(world, "farm", Occupation.Professionals));
        Assert.Equal(0, Target(world, "farm", Occupation.Technologists));
    }

    [Fact]
    public void FullyAutomatedFarm_UsesTheHundredPercentMix()
    {
        var world = WorldWithOneLine("farm/main", 0, F("10"), Fixed.One, Fixed.Zero);
        Staffing.WeeklyState(world, 0);
        // 10 levels × 1,000 staff, mix F55 S20 T15 P10.
        Assert.Equal(5_500, Target(world, "farm", Occupation.Farmers));
        Assert.Equal(2_000, Target(world, "farm", Occupation.Skilled));
        Assert.Equal(1_500, Target(world, "farm", Occupation.Technologists));
        Assert.Equal(1_000, Target(world, "farm", Occupation.Professionals));
    }

    [Fact]
    public void HalfAutomatedFarm_MixesLinearly()
    {
        var world = WorldWithOneLine("farm/main", 0, Fixed.One, F("0.5"), Fixed.Zero);
        Staffing.WeeklyState(world, 0);
        long staff = Staffing.StaffPerLevel(Data.Recipes, Gen("farm/main", 1), F("0.5")).ToLongTruncated(); // ≈ 15,811
        // Farmers: 96% → 55% gives 75.5%; technologists 0% → 15% gives 7.5%.
        Assert.InRange(Target(world, "farm", Occupation.Farmers), staff * 755 / 1000 - 1, staff * 755 / 1000 + 1);
        Assert.InRange(Target(world, "farm", Occupation.Technologists), staff * 75 / 1000 - 1, staff * 75 / 1000 + 1);
    }

    [Fact]
    public void LegacyGeneration_ClampsAutomationToItsCeiling()
    {
        // Legacy integrated steel (slot 0) has a 0.5 ceiling: at a_d = 0.9 it staffs as at 0.5,
        // and its staff is 1.3 × the line's.
        var world = WorldWithOneLine("steel_mill/blast_furnace", 0, Fixed.One, F("0.9"), Fixed.Zero);
        Staffing.WeeklyState(world, 0);
        int g = Gen("steel_mill/blast_furnace", 1);
        Fixed perLevel = Staffing.StaffPerLevel(Data.Recipes, g, F("0.5"));
        long total = 0;
        for (int o = 0; o < DataCounts.Occupations; o++)
            total += Target(world, "steel_mill", (Occupation)o);
        Assert.InRange(total, perLevel.ToLongTruncated() - DataCounts.Occupations, perLevel.ToLongTruncated());
    }

    [Fact]
    public void Staff_EqualsTargetWhenLabourIsPlentiful()
    {
        var world = WorldWithOneLine("farm/main", 0, F("0.01"), Fixed.Zero, Fixed.Zero);
        Staffing.WeeklyState(world, 0);
        Assert.Equal(2_400, Staff(world, "farm", Occupation.Farmers));
    }

    [Fact]
    public void ShortLabour_IsSharedInProportionToTargets()
    {
        // Two establishments both wanting skilled workers; the state has fewer than they want.
        var world = WorldWithOneLine("farm/main", 0, F("2000"), Fixed.Zero, Fixed.Zero);
        int l = Line("machinery_works/main");
        world.Establishments.Capital[l * DataCounts.GenerationsPerLine] =
            F("50") * Data.CapitalClasses.Kappa[Data.Lines.CapitalClass[l]] * Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);
        Staffing.WeeklyState(world, 0);

        long supply = 0;
        for (int i = world.States.PopStart[0]; i < world.States.PopStart[0] + world.States.PopCount[0]; i++)
            if (world.Pops.Occupation[i] == (byte)Occupation.Skilled)
                supply += (Fixed.FromInt(world.Pops.Size[i]) * world.Pops.WorkingShare[i]).ToLongTruncated();
        long farmWants = Target(world, "farm", Occupation.Skilled), worksWants = Target(world, "machinery_works", Occupation.Skilled);
        Assert.True(farmWants + worksWants > supply, "the test needs a shortage of skilled workers");

        long farmGets = Staff(world, "farm", Occupation.Skilled), worksGets = Staff(world, "machinery_works", Occupation.Skilled);
        Assert.InRange(farmGets + worksGets, supply - 2, supply);
        Assert.Equal(farmWants * supply / (farmWants + worksWants), farmGets);
    }

    [Fact]
    public void IdleEstablishments_WantNobody()
    {
        var world = WorldWithOneLine("farm/main", 0, Fixed.One, Fixed.Zero, Fixed.Zero);
        Staffing.WeeklyState(world, 0);
        for (int o = 0; o < DataCounts.Occupations; o++)
            Assert.Equal(0, Target(world, "refinery", (Occupation)o));
    }

    [Fact]
    public void GeneratedWorld_StartsStaffed()
    {
        var world = TestWorldGenerator.Generate(Data, 2037);
        long targets = 0, staff = 0;
        for (int i = 0; i < world.Establishments.Count * DataCounts.Occupations; i++)
        {
            Assert.True(world.Establishments.Staff[i] <= world.Establishments.StaffTarget[i]);
            targets += world.Establishments.StaffTarget[i];
            staff += world.Establishments.Staff[i];
        }
        Assert.True(staff * 100 / targets >= 90, $"only {staff * 100 / targets}% staffed");
    }
}
