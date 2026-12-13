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

        // The hash covers every field (StateHashTests.EveryField_AffectsTheHash checks that).
        Assert.Equal(StateHash.Compute(a), StateHash.Compute(b));
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentWorlds()
    {
        var a = TestWorldGenerator.Generate(seed: 1);
        var b = TestWorldGenerator.Generate(seed: 2);

        Assert.NotEqual(a.Pops.Size, b.Pops.Size);
    }

    [Fact]
    public void Counts_MatchPhase0Target()
    {
        Assert.Equal(3_000, DefaultWorld.Provinces.Count);
        Assert.Equal(50, DefaultWorld.NationCount);
        Assert.InRange(DefaultWorld.States.Count, 400, 600);   // ~3,000 / 6
        Assert.InRange(DefaultWorld.Pops.Count, 85_000, 95_000); // ~3,000 × 30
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
        Assert.Equal(new[] { 3, 3, 3, 1 }, tiny.States.ProvinceCount);
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void ProvinceRanges_AreContiguousAndCoverEveryProvince(string name)
    {
        var world = Make(name);
        int expectedStart = 0;
        for (int s = 0; s < world.States.Count; s++)
        {
            Assert.Equal(expectedStart, world.States.ProvinceStart[s]);
            Assert.True(world.States.ProvinceCount[s] > 0, $"state {s} has no provinces");
            for (int p = expectedStart; p < expectedStart + world.States.ProvinceCount[s]; p++)
                Assert.Equal(s, world.Provinces.State[p]);
            expectedStart += world.States.ProvinceCount[s];
        }
        Assert.Equal(world.Provinces.Count, expectedStart);
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void PopRanges_AreContiguousAndCoverEveryPop(string name)
    {
        var world = Make(name);
        int expectedStart = 0;
        for (int p = 0; p < world.Provinces.Count; p++)
        {
            Assert.Equal(expectedStart, world.Provinces.PopStart[p]);
            Assert.True(world.Provinces.PopCount[p] > 0, $"province {p} has no pops");
            for (int i = expectedStart; i < expectedStart + world.Provinces.PopCount[p]; i++)
                Assert.Equal(p, world.Pops.Province[i]);
            expectedStart += world.Provinces.PopCount[p];
        }
        Assert.Equal(world.Pops.Count, expectedStart);
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void StatePopRanges_AgreeWithProvinceRanges(string name)
    {
        var world = Make(name);
        for (int s = 0; s < world.States.Count; s++)
        {
            int firstProvince = world.States.ProvinceStart[s];
            int lastProvince = firstProvince + world.States.ProvinceCount[s] - 1;
            int expectedStart = world.Provinces.PopStart[firstProvince];
            int expectedEnd = world.Provinces.PopStart[lastProvince] + world.Provinces.PopCount[lastProvince];

            Assert.Equal(expectedStart, world.States.PopStart[s]);
            Assert.Equal(expectedEnd - expectedStart, world.States.PopCount[s]);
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
        for (int s = 0; s < DefaultWorld.States.Count; s++)
            Assert.InRange(DefaultWorld.States.Owner[s], 0, DefaultWorld.NationCount - 1);

        for (int i = 0; i < DefaultWorld.Pops.Count; i++)
        {
            Assert.InRange(DefaultWorld.Pops.Size[i], config.MinPopSize, config.MaxPopSize);
            Assert.InRange(DefaultWorld.Pops.Type[i], 0, config.PopTypeCount - 1);
            Assert.InRange(DefaultWorld.Pops.Culture[i], 0, config.CultureCount - 1);
            Assert.InRange(DefaultWorld.Pops.Language[i], 0, config.LanguageCount - 1);
            Assert.InRange(DefaultWorld.Pops.Religion[i], 0, config.ReligionCount - 1);
            Assert.InRange(DefaultWorld.Pops.AgeBand[i], 0, 2);
            Assert.InRange(DefaultWorld.Pops.Education[i], 0, 2);
            Assert.InRange(DefaultWorld.Pops.Wealth[i].Raw, 0, ten.Raw);
            Assert.InRange(DefaultWorld.Pops.Militancy[i].Raw, 0, ten.Raw);
            Assert.InRange(DefaultWorld.Pops.Consciousness[i].Raw, 0, ten.Raw);
        }
    }

    [Fact]
    public void MostPops_ShareTheirNationsCulture()
    {
        int native = 0;
        for (int i = 0; i < DefaultWorld.Pops.Count; i++)
        {
            int nation = DefaultWorld.States.Owner[DefaultWorld.Provinces.State[DefaultWorld.Pops.Province[i]]];
            if (DefaultWorld.Pops.Culture[i] == nation)
                native++;
        }
        // 90% native by config, plus a few random draws that happen to match.
        Assert.InRange(native * 100 / DefaultWorld.Pops.Count, 88, 93);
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
}
