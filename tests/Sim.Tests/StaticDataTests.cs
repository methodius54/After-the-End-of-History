using Sim.Core;
using Sim.Core.Data;
using Sim.Scenario;

namespace Sim.Tests;

/// <summary>
/// The compiled game data against the Phase 1 spec: counts, the level definition, and spot
/// checks of values transcribed from its appendices.
/// </summary>
public class StaticDataTests
{
    private static readonly string DataDirectory = TestData.Directory;
    private static readonly StaticData Data = TestData.Static;

    private static Fixed F(string text) => FixedParser.TryParse(text, out var v, out _) ? v : throw new FormatException(text);
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Line(string id) => Array.IndexOf(Data.Lines.Id, id);

    // ---- Counts (spec sections 4.1, 4.2 and 5.1) ----

    [Fact]
    public void Products_Are49Goods3Networks9Services()
    {
        Assert.Equal(49, Data.Products.Kind.Count(k => k == ProductKind.Good));
        Assert.Equal(3, Data.Products.Kind.Count(k => k == ProductKind.Network));
        Assert.Equal(9, Data.Products.Kind.Count(k => k == ProductKind.Service));
    }

    [Theory]
    [InlineData(GoodTier.Raw, 14)]
    [InlineData(GoodTier.Intermediate, 13)]
    [InlineData(GoodTier.Advanced, 9)]
    [InlineData(GoodTier.Consumer, 7)]
    [InlineData(GoodTier.Military, 5)]
    [InlineData(GoodTier.Housing, 1)]
    public void Goods_HaveTheSpecsTierCounts(GoodTier tier, int count) =>
        Assert.Equal(count, Data.Products.Tier.Count(t => t == tier));

    [Fact]
    public void StrategicGoods_AreTheSpecsSixteen() =>
        Assert.Equal(16, Data.Products.IsStrategic.Count(s => s));

    [Fact]
    public void Buildings_Are53WithTheSpecsCategories()
    {
        Assert.Equal(53, Data.Buildings.Count);
        var expected = new Dictionary<string, int>
        {
            ["extraction"] = 12, ["processing"] = 13, ["advanced"] = 8, ["consumer"] = 4,
            ["defence"] = 3, ["energy"] = 3, ["services"] = 10,
        };
        foreach (var (category, count) in expected)
            Assert.Equal(count, Data.Buildings.Category.Count(c => c == category));
    }

    [Fact]
    public void Lines_Are68InContiguousBuildingRanges()
    {
        Assert.Equal(68, Data.Lines.Count);
        int next = 0;
        for (int b = 0; b < Data.Buildings.Count; b++)
        {
            Assert.Equal(next, Data.Buildings.LineStart[b]);
            for (int l = next; l < next + Data.Buildings.LineCount[b]; l++)
                Assert.Equal(b, Data.Lines.Building[l]);
            next += Data.Buildings.LineCount[b];
        }
        Assert.Equal(Data.Lines.Count, next);
    }

    // ---- The level definition (spec 2.3) checks every transcribed output and price ----

    [Fact]
    public void EveryLine_ProducesAbout2740MoneyUnitsADayPerLevel()
    {
        // A level is $1bn of output a year at reference price: 2,740 money units a day.
        for (int l = 0; l < Data.Lines.Count; l++)
        {
            Fixed value = Data.Lines.OutputQty[l] * Data.Products.ReferencePrice[Data.Lines.Output[l]];
            long units = value.ToLongTruncated();
            Assert.True(units >= 2_712 && units <= 2_768, $"{Data.Lines.Id[l]}: {value} money units a day, not about 2,740");
        }
    }

    // ---- Spot checks against the appendices ----

    [Fact]
    public void Farm_RecipeMatchesAppendixB()
    {
        int farm = Line("farm/main");
        Assert.Equal(Product("grain"), Data.Lines.Output[farm]);
        Assert.Equal(F("9132"), Data.Lines.OutputQty[farm]);
        Assert.Equal(F("183"), Data.Lines.ElectricityAt0[farm]);
        var inputs = InputsOf(farm);
        Assert.Equal(F("731"), inputs["fertiliser"]);
        Assert.Equal(F("274"), inputs["refined_fuel"]);
        Assert.Equal(F("36.5"), inputs["chemicals"]);
        Assert.Equal(F("110"), inputs["business_services"]);
        Assert.Equal(4, inputs.Count);
    }

    [Fact]
    public void Farm_StaffingMatchesAppendixC()
    {
        int farm = Line("farm/main");
        Assert.Equal(F("250000"), Data.Lines.StaffAt0[farm]);
        Assert.Equal(F("1000"), Data.Lines.StaffAt100[farm]);
        Assert.Equal(F("0.96"), Mix(Data.Lines.MixAt0, farm, Occupation.Farmers));
        Assert.Equal(F("0.15"), Mix(Data.Lines.MixAt100, farm, Occupation.Technologists));
        Assert.Equal(F("0.75"), Data.Lines.BaseAutomation2037[farm * DataCounts.Majors + (int)Major.UnitedStates]);
        Assert.Equal(F("0.24"), Data.Lines.BaseAutomation2037[farm * DataCounts.Majors + (int)Major.China]);
    }

    [Fact]
    public void EveryMix_AddsUpToOne()
    {
        for (int l = 0; l < Data.Lines.Count; l++)
        {
            Fixed at0 = Fixed.Zero, at100 = Fixed.Zero;
            for (int o = 0; o < DataCounts.Occupations; o++)
            {
                at0 += Data.Lines.MixAt0[l * DataCounts.Occupations + o];
                at100 += Data.Lines.MixAt100[l * DataCounts.Occupations + o];
            }
            Assert.Equal(Fixed.One, at0);
            Assert.Equal(Fixed.One, at100);
        }
    }

    [Fact]
    public void Fabs_PayUpkeepInChipTools()
    {
        Assert.Equal(Product("chip_tools"), Data.Lines.UpkeepProduct[Line("advanced_fab/main")]);
        Assert.Equal(Product("chip_tools"), Data.Lines.UpkeepProduct[Line("commodity_fab/main")]);
        Assert.Equal(Product("machinery"), Data.Lines.UpkeepProduct[Line("steel_mill/blast_furnace")]);
    }

    [Fact]
    public void GovernmentOffice_IsStateOwnedOnly()
    {
        for (int b = 0; b < Data.Buildings.Count; b++)
            Assert.Equal(Data.Buildings.Id[b] == "government_office", Data.Buildings.StateOwnedOnly[b]);
    }

    [Fact]
    public void NeedsBasket_CostsAppendixEsAmountBeforeTheRetailMargin()
    {
        // Appendix E: $1,456 a person a year, of which $118 is the retail margin.
        Fixed cost = Fixed.Zero;
        for (int i = 0; i < Data.Needs.Count; i++)
            cost += Data.Needs.QtyPerPersonYear[i] * Data.Products.ReferencePrice[Data.Needs.Product[i]];
        Assert.Equal(F("1.338"), cost);
    }

    // ---- Generations (spec 5.2, 5.8) ----

    [Fact]
    public void EveryLine_HasExactlyOneBaseGeneration()
    {
        for (int l = 0; l < Data.Lines.Count; l++)
        {
            Assert.True(Data.Lines.GenerationCount[l] >= 1);
            int bases = 0;
            for (int g = Data.Lines.GenerationStart[l]; g < Data.Lines.GenerationStart[l] + Data.Lines.GenerationCount[l]; g++)
            {
                Assert.Equal(l, Data.Generations.Line[g]);
                if (Data.Generations.IsBase[g]) bases++;
            }
            Assert.Equal(1, bases);
        }
    }

    [Fact]
    public void SteelMill_LegacyGenerationAppliesToBothLines()
    {
        foreach (string id in new[] { "steel_mill/blast_furnace", "steel_mill/direct_reduction" })
        {
            int g = Data.Lines.GenerationStart[Line(id)];
            Assert.Equal("Legacy integrated", Data.Generations.Name[g]);
            Assert.Equal(F("0.5"), Data.Generations.AutomationCeiling[g]);
            Assert.Equal(4, Data.Generations.ModifierCount[g]);
            int last = Data.Generations.ModifierStart[g] + 3;
            Assert.Equal(ModifierTarget.Staff, Data.Generations.ModifierTargetKind[last]);
            Assert.Equal(ModifierOp.Multiply, Data.Generations.ModifierOperation[last]);
            Assert.Equal(F("1.3"), Data.Generations.ModifierValue[last]);
        }
        Assert.Equal(2, Data.Lines.GenerationCount[Line("steel_mill/blast_furnace")]);
        Assert.Equal(3, Data.Lines.GenerationCount[Line("steel_mill/direct_reduction")]);
    }

    [Fact]
    public void LearningGroups_FollowSection58()
    {
        int battery = Data.Lines.GenerationStart[Line("battery_plant/main")];
        Assert.Equal(F("0.2"), Data.Generations.LearningRate[battery]);
        Assert.Equal(F("0.3"), Data.Generations.LearningFloor[battery]);
        int farm = Data.Lines.GenerationStart[Line("farm/main")];
        Assert.Equal(F("0.05"), Data.Generations.LearningRate[farm]);
        Assert.Equal(Fixed.One, Data.Generations.AutomationCeiling[farm]);
    }

    // ---- Capital classes (spec 10.1) ----

    [Fact]
    public void CapitalClasses_MatchSection101()
    {
        Assert.Equal(17, Data.CapitalClasses.Count);
        Fixed Kappa(string line) => Data.CapitalClasses.Kappa[Data.Lines.CapitalClass[Line(line)]];
        Assert.Equal(F("1.0"), Kappa("farm/main"));
        Assert.Equal(F("2.0"), Kappa("oil_field/main"));
        Assert.Equal(F("1.5"), Kappa("steel_mill/blast_furnace"));
        Assert.Equal(F("12"), Kappa("power_plant/nuclear"));
        Assert.Equal(F("1.5"), Kappa("power_plant/gas"));
        Assert.Equal(F("5.7"), Kappa("power_plant/solar"));
        Assert.Equal(F("4.0"), Kappa("advanced_fab/main"));
        Assert.Equal(F("20"), Kappa("residential_housing/main"));
        Assert.Equal(F("0.3"), Kappa("construction_company/main"));
        Assert.Equal(F("0.6"), Kappa("government_office/main"));
        int nuclear = Data.Lines.CapitalClass[Line("power_plant/nuclear")];
        Assert.Equal(84, Data.CapitalClasses.BuildMonths[nuclear]);
        Assert.Equal(F("0.02"), Data.CapitalClasses.Wear[nuclear]);
    }

    [Fact]
    public void NoLine_HasMoreThanThreeGenerations()
    {
        for (int l = 0; l < Data.Lines.Count; l++)
            Assert.InRange(Data.Lines.GenerationCount[l], 1, DataCounts.GenerationsPerLine);
    }

    // ---- Hash ----

    [Fact]
    public void Hash_IsStableAndSensitive()
    {
        var other = StaticDataCompiler.Load(DataDirectory);
        ulong hash = StaticDataHash.Compute(Data);
        Assert.Equal(hash, StaticDataHash.Compute(other));

        other.Lines.InputQty[5] += Fixed.FromRaw(1);
        Assert.NotEqual(hash, StaticDataHash.Compute(other));
    }

    // ---- Error reporting ----

    [Fact]
    public void CsvErrors_NameTheFileAndLine()
    {
        var error = Assert.Throws<ScenarioDataException>(
            () => CsvTable.Parse("test.csv", new[] { "# comment", "a,b", "1,2", "3" }));
        Assert.StartsWith("test.csv:4:", error.Message);
    }

    [Fact]
    public void CompilerErrors_NameTheFileAndLine()
    {
        // Copy the real data, break one value, and check the message points at it.
        string dir = Path.Combine(Path.GetTempPath(), "aeh-data-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (string file in Directory.GetFiles(DataDirectory, "*.csv"))
                File.Copy(file, Path.Combine(dir, Path.GetFileName(file)));
            string[] lines = File.ReadAllLines(Path.Combine(dir, "lines.csv"));
            int farm = Array.FindIndex(lines, l => l.StartsWith("farm,main,", StringComparison.Ordinal));
            lines[farm] = lines[farm].Replace("F96 S2 P2", "F96 S2 P3");
            File.WriteAllLines(Path.Combine(dir, "lines.csv"), lines);

            var error = Assert.Throws<ScenarioDataException>(() => StaticDataCompiler.Load(dir));
            Assert.StartsWith($"lines.csv:{farm + 1}:", error.Message);
            Assert.Contains("101%", error.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- Parsing numbers without floating point ----

    [Theory]
    [InlineData("0", 0)]
    [InlineData("12", 120_000)]
    [InlineData("-0.0068", -68)]
    [InlineData("304414", 3_044_140_000)]
    [InlineData("0.5", 5_000)]
    [InlineData(".25", 2_500)]
    public void FixedParser_ParsesDecimals(string text, long raw)
    {
        Assert.True(FixedParser.TryParse(text, out var value, out _));
        Assert.Equal(raw, value.Raw);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.23456")]
    [InlineData("1e5")]
    [InlineData("1,000")]
    [InlineData("12.")]
    [InlineData("-")]
    [InlineData("99999999999999999")]
    public void FixedParser_RejectsBadText(string text) =>
        Assert.False(FixedParser.TryParse(text, out _, out _));

    private static Dictionary<string, Fixed> InputsOf(int line)
    {
        var result = new Dictionary<string, Fixed>();
        for (int i = Data.Lines.InputStart[line]; i < Data.Lines.InputStart[line] + Data.Lines.InputCount[line]; i++)
            result.Add(Data.Products.Id[Data.Lines.InputProduct[i]], Data.Lines.InputQty[i]);
        return result;
    }

    private static Fixed Mix(Fixed[] mix, int line, Occupation occupation) =>
        mix[line * DataCounts.Occupations + (int)occupation];
}
