using Sim.Core;

namespace Sim.Tests;

public class TestWorldGeneratorTests
{
    // Generating takes a few ms; share one default world across the read-only tests.
    private static readonly SimState DefaultWorld = TestWorldGenerator.Generate(seed: 2037);

    [Fact]
    public void SameSeed_GivesIdenticalState()
    {
        var a = TestWorldGenerator.Generate(seed: 2037);
        var b = TestWorldGenerator.Generate(seed: 2037);

        AssertSameState(a, b);
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentWorlds()
    {
        var a = TestWorldGenerator.Generate(seed: 1);
        var b = TestWorldGenerator.Generate(seed: 2);

        Assert.NotEqual(a.PopSize, b.PopSize);
    }

    [Fact]
    public void Counts_MatchPhase0Target()
    {
        Assert.Equal(3_000, DefaultWorld.ProvinceCount);
        Assert.Equal(50, DefaultWorld.NationCount);
        Assert.InRange(DefaultWorld.StateCount, 400, 600);   // ~3,000 / 6
        Assert.InRange(DefaultWorld.PopCount, 85_000, 95_000); // ~3,000 × 30
    }

    /// <summary>
    /// Several seeds, plus a tiny world whose last state must take a short remainder
    /// (10 provinces in states of exactly 3 leaves a last state of 1).
    /// </summary>
    public static TheoryData<string> Worlds => new() { "seed 2037", "seed 1", "seed 99", "seed 123456789", "tiny" };

    private static SimState Make(string name) => name == "tiny"
        ? TestWorldGenerator.Generate(7, new TestWorldConfig { ProvinceCount = 10, MinProvincesPerState = 3, MaxProvincesPerState = 3, NationCount = 2 })
        : TestWorldGenerator.Generate(ulong.Parse(name.Substring(5)));

    [Fact]
    public void TinyWorld_HasShortLastState()
    {
        var tiny = Make("tiny");
        Assert.Equal(new[] { 3, 3, 3, 1 }, tiny.StateProvinceCount);
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void ProvinceRanges_AreContiguousAndCoverEveryProvince(string name)
    {
        var world = Make(name);
        int expectedStart = 0;
        for (int s = 0; s < world.StateCount; s++)
        {
            Assert.Equal(expectedStart, world.StateProvinceStart[s]);
            Assert.True(world.StateProvinceCount[s] > 0, $"state {s} has no provinces");
            for (int p = expectedStart; p < expectedStart + world.StateProvinceCount[s]; p++)
                Assert.Equal(s, world.ProvinceState[p]);
            expectedStart += world.StateProvinceCount[s];
        }
        Assert.Equal(world.ProvinceCount, expectedStart);
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void PopRanges_AreContiguousAndCoverEveryPop(string name)
    {
        var world = Make(name);
        int expectedStart = 0;
        for (int p = 0; p < world.ProvinceCount; p++)
        {
            Assert.Equal(expectedStart, world.ProvincePopStart[p]);
            Assert.True(world.ProvincePopCount[p] > 0, $"province {p} has no pops");
            for (int i = expectedStart; i < expectedStart + world.ProvincePopCount[p]; i++)
                Assert.Equal(p, world.PopProvince[i]);
            expectedStart += world.ProvincePopCount[p];
        }
        Assert.Equal(world.PopCount, expectedStart);
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void StatePopRanges_AgreeWithProvinceRanges(string name)
    {
        var world = Make(name);
        for (int s = 0; s < world.StateCount; s++)
        {
            int firstProvince = world.StateProvinceStart[s];
            int lastProvince = firstProvince + world.StateProvinceCount[s] - 1;
            int expectedStart = world.ProvincePopStart[firstProvince];
            int expectedEnd = world.ProvincePopStart[lastProvince] + world.ProvincePopCount[lastProvince];

            Assert.Equal(expectedStart, world.StatePopStart[s]);
            Assert.Equal(expectedEnd - expectedStart, world.StatePopCount[s]);
        }
    }

    [Fact]
    public void InvalidConfig_Throws()
    {
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(1, new TestWorldConfig { CultureCount = 40_000 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(1, new TestWorldConfig { PopTypeCount = 300 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(1, new TestWorldConfig { MinPopsPerProvince = 50, MaxPopsPerProvince = 10 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(1, new TestWorldConfig { MinProvincesPerState = 0 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(1, new TestWorldConfig { NationCount = 0 }));
    }

    [Fact]
    public void Attributes_AreInRange()
    {
        var config = new TestWorldConfig();
        var ten = Fixed.FromInt(10);
        for (int s = 0; s < DefaultWorld.StateCount; s++)
            Assert.InRange(DefaultWorld.StateOwner[s], 0, DefaultWorld.NationCount - 1);

        for (int i = 0; i < DefaultWorld.PopCount; i++)
        {
            Assert.InRange(DefaultWorld.PopSize[i], config.MinPopSize, config.MaxPopSize);
            Assert.InRange(DefaultWorld.PopType[i], 0, config.PopTypeCount - 1);
            Assert.InRange(DefaultWorld.PopCulture[i], 0, config.CultureCount - 1);
            Assert.InRange(DefaultWorld.PopLanguage[i], 0, config.LanguageCount - 1);
            Assert.InRange(DefaultWorld.PopReligion[i], 0, config.ReligionCount - 1);
            Assert.InRange(DefaultWorld.PopAgeBand[i], 0, 2);
            Assert.InRange(DefaultWorld.PopEducation[i], 0, 2);
            Assert.InRange(DefaultWorld.PopWealth[i].Raw, 0, ten.Raw);
            Assert.InRange(DefaultWorld.PopMilitancy[i].Raw, 0, ten.Raw);
            Assert.InRange(DefaultWorld.PopConsciousness[i].Raw, 0, ten.Raw);
        }
    }

    [Fact]
    public void MostPops_ShareTheirNationsCulture()
    {
        int native = 0;
        for (int i = 0; i < DefaultWorld.PopCount; i++)
        {
            int nation = DefaultWorld.StateOwner[DefaultWorld.ProvinceState[DefaultWorld.PopProvince[i]]];
            if (DefaultWorld.PopCulture[i] == nation)
                native++;
        }
        // 90% native by config, plus a few random draws that happen to match.
        Assert.InRange(native * 100 / DefaultWorld.PopCount, 88, 93);
    }

    [Fact]
    public void Generation_LeavesSimRandomReadyToContinue()
    {
        var a = TestWorldGenerator.Generate(seed: 2037);
        var b = TestWorldGenerator.Generate(seed: 2037);

        // The sim continues from the generator's RNG, so it must be in the same place.
        Assert.Equal(a.Random.NextUInt64(), b.Random.NextUInt64());
        Assert.Equal(0, a.Tick);
    }

    private static void AssertSameState(SimState a, SimState b)
    {
        Assert.Equal(a.StateCount, b.StateCount);
        Assert.Equal(a.PopCount, b.PopCount);
        Assert.Equal(a.StateOwner, b.StateOwner);
        Assert.Equal(a.StateProvinceStart, b.StateProvinceStart);
        Assert.Equal(a.StateProvinceCount, b.StateProvinceCount);
        Assert.Equal(a.StatePopStart, b.StatePopStart);
        Assert.Equal(a.StatePopCount, b.StatePopCount);
        Assert.Equal(a.ProvinceState, b.ProvinceState);
        Assert.Equal(a.ProvincePopStart, b.ProvincePopStart);
        Assert.Equal(a.ProvincePopCount, b.ProvincePopCount);
        Assert.Equal(a.ProvinceScratch, b.ProvinceScratch);
        Assert.Equal(a.PopProvince, b.PopProvince);
        Assert.Equal(a.PopSize, b.PopSize);
        Assert.Equal(a.PopType, b.PopType);
        Assert.Equal(a.PopCulture, b.PopCulture);
        Assert.Equal(a.PopLanguage, b.PopLanguage);
        Assert.Equal(a.PopReligion, b.PopReligion);
        Assert.Equal(a.PopAgeBand, b.PopAgeBand);
        Assert.Equal(a.PopEducation, b.PopEducation);
        Assert.Equal(a.PopWealth, b.PopWealth);
        Assert.Equal(a.PopMilitancy, b.PopMilitancy);
        Assert.Equal(a.PopConsciousness, b.PopConsciousness);
    }
}
