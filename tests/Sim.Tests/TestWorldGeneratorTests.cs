using Sim.Core;

namespace Sim.Tests;

public class TestWorldGeneratorTests
{
    // Generating takes a few ms; share one default world across the read-only tests.
    private static readonly SimState World = TestWorldGenerator.Generate(seed: 2037);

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
        Assert.Equal(3_000, World.ProvinceCount);
        Assert.Equal(50, World.NationCount);
        Assert.InRange(World.StateCount, 400, 600);   // ~3,000 / 6
        Assert.InRange(World.PopCount, 85_000, 95_000); // ~3,000 × 30
    }

    [Fact]
    public void ProvinceRanges_AreContiguousAndCoverEveryProvince()
    {
        int expectedStart = 0;
        for (int s = 0; s < World.StateCount; s++)
        {
            Assert.Equal(expectedStart, World.StateProvinceStart[s]);
            Assert.True(World.StateProvinceCount[s] > 0, $"state {s} has no provinces");
            for (int p = expectedStart; p < expectedStart + World.StateProvinceCount[s]; p++)
                Assert.Equal(s, World.ProvinceState[p]);
            expectedStart += World.StateProvinceCount[s];
        }
        Assert.Equal(World.ProvinceCount, expectedStart);
    }

    [Fact]
    public void PopRanges_AreContiguousAndCoverEveryPop()
    {
        int expectedStart = 0;
        for (int p = 0; p < World.ProvinceCount; p++)
        {
            Assert.Equal(expectedStart, World.ProvincePopStart[p]);
            Assert.True(World.ProvincePopCount[p] > 0, $"province {p} has no pops");
            for (int i = expectedStart; i < expectedStart + World.ProvincePopCount[p]; i++)
                Assert.Equal(p, World.PopProvince[i]);
            expectedStart += World.ProvincePopCount[p];
        }
        Assert.Equal(World.PopCount, expectedStart);
    }

    [Fact]
    public void StatePopRanges_AgreeWithProvinceRanges()
    {
        for (int s = 0; s < World.StateCount; s++)
        {
            int firstProvince = World.StateProvinceStart[s];
            int lastProvince = firstProvince + World.StateProvinceCount[s] - 1;
            int expectedStart = World.ProvincePopStart[firstProvince];
            int expectedEnd = World.ProvincePopStart[lastProvince] + World.ProvincePopCount[lastProvince];

            Assert.Equal(expectedStart, World.StatePopStart[s]);
            Assert.Equal(expectedEnd - expectedStart, World.StatePopCount[s]);
        }
    }

    [Fact]
    public void Attributes_AreInRange()
    {
        var config = new TestWorldConfig();
        var ten = Fixed.FromInt(10);
        for (int s = 0; s < World.StateCount; s++)
            Assert.InRange(World.StateOwner[s], 0, World.NationCount - 1);

        for (int i = 0; i < World.PopCount; i++)
        {
            Assert.InRange(World.PopSize[i], config.MinPopSize, config.MaxPopSize);
            Assert.InRange(World.PopType[i], 0, config.PopTypeCount - 1);
            Assert.InRange(World.PopCulture[i], 0, config.CultureCount - 1);
            Assert.InRange(World.PopLanguage[i], 0, config.LanguageCount - 1);
            Assert.InRange(World.PopReligion[i], 0, config.ReligionCount - 1);
            Assert.InRange(World.PopAgeBand[i], 0, 2);
            Assert.InRange(World.PopEducation[i], 0, 2);
            Assert.InRange(World.PopWealth[i].Raw, 0, ten.Raw);
            Assert.InRange(World.PopMilitancy[i].Raw, 0, ten.Raw);
            Assert.InRange(World.PopConsciousness[i].Raw, 0, ten.Raw);
        }
    }

    [Fact]
    public void MostPops_ShareTheirNationsCulture()
    {
        int native = 0;
        for (int i = 0; i < World.PopCount; i++)
        {
            int nation = World.StateOwner[World.ProvinceState[World.PopProvince[i]]];
            if (World.PopCulture[i] == nation)
                native++;
        }
        // 90% native by config, plus a few random draws that happen to match.
        Assert.InRange(native * 100 / World.PopCount, 88, 93);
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
