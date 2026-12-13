using Sim.Core;
using Sim.Core.Data;

namespace Sim.Tests;

public class TestWorldGeneratorTests
{
    // Generating takes a few ms; share one default world across the read-only tests.
    private static readonly SimState DefaultWorld = TestWorldGenerator.Generate(TestData.Static, seed: 2037);

    [Fact]
    public void SameSeed_GivesIdenticalState()
    {
        var a = TestWorldGenerator.Generate(TestData.Static, seed: 2037);
        var b = TestWorldGenerator.Generate(TestData.Static, seed: 2037);

        // The hash covers every field (StateHashTests.EveryField_AffectsTheHash checks that).
        Assert.Equal(StateHash.Compute(a), StateHash.Compute(b));
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentWorlds()
    {
        var a = TestWorldGenerator.Generate(TestData.Static, seed: 1);
        var b = TestWorldGenerator.Generate(TestData.Static, seed: 2);

        Assert.NotEqual(a.Pops.Size, b.Pops.Size);
    }

    [Fact]
    public void Counts_MatchTheTarget()
    {
        Assert.Equal(3_000, DefaultWorld.Provinces.Count);
        Assert.Equal(50, DefaultWorld.NationCount);
        Assert.Equal(26, DefaultWorld.Regions.Count);
        Assert.Equal(4, DefaultWorld.Slots.Count);
        Assert.InRange(DefaultWorld.States.Count, 400, 600);   // ~3,000 / 6
        Assert.InRange(DefaultWorld.Pops.Count, 75_000, 87_000); // ~3,000 × 3 groups × 9 occupations
    }

    [Fact]
    public void WorldPopulation_IsAbout2037s()
    {
        long people = 0;
        for (int i = 0; i < DefaultWorld.Pops.Count; i++)
            people += DefaultWorld.Pops.Size[i];
        Assert.InRange(people, 7_500_000_000L, 10_500_000_000L);
    }

    /// <summary>
    /// Several seeds, plus a tiny world whose last state must take a short remainder
    /// (10 provinces in states of exactly 3 leaves a last state of 1).
    /// </summary>
    public static TheoryData<string> Worlds => new() { "seed 2037", "seed 1", "seed 99", "seed 123456789", "tiny" };

    private static SimState Make(string name) => name == "tiny"
        ? TestWorldGenerator.Generate(TestData.Static, 7, new TestWorldConfig { ProvinceCount = 10, MinProvincesPerState = 3, MaxProvincesPerState = 3, NationCount = 4 })
        : TestWorldGenerator.Generate(TestData.Static, ulong.Parse(name.Substring(5)));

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
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { CultureCount = 40_000 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { ReligionCount = 300 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { MinIdentityGroups = 5, MaxIdentityGroups = 2 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { MaxGroupSize = 500_000_000 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { NationCount = 3 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { MinProvincesPerState = 0 }));
        Assert.Throws<ArgumentException>(() => TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { NationCount = 0 }));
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
            Assert.True(DefaultWorld.Pops.Size[i] >= 0);
            Assert.InRange(DefaultWorld.Pops.Culture[i], 0, config.CultureCount - 1);
            Assert.InRange(DefaultWorld.Pops.Language[i], 0, config.LanguageCount - 1);
            Assert.InRange(DefaultWorld.Pops.Religion[i], 0, config.ReligionCount - 1);
            Assert.InRange(DefaultWorld.Pops.WorkingShare[i].Raw, 4_500, 5_500);
            Assert.InRange(DefaultWorld.Pops.RetiredShare[i].Raw, 1_000, 2_500);
            Fixed education = Fixed.Zero;
            for (int level = 0; level < DataCounts.EducationLevels; level++)
                education += DefaultWorld.Pops.EducationShare[i * DataCounts.EducationLevels + level];
            Assert.Equal(Fixed.One, education);
            Assert.InRange(DefaultWorld.Pops.Wealth[i].Raw, 0, ten.Raw);
            Assert.InRange(DefaultWorld.Pops.Militancy[i].Raw, 0, ten.Raw);
            Assert.InRange(DefaultWorld.Pops.Consciousness[i].Raw, 0, ten.Raw);
        }
    }

    [Theory]
    [MemberData(nameof(Worlds))]
    public void Layout_PassesTheStructuralChecks(string name) =>
        Assert.Null(SimStateLayout.FindProblem(Make(name)));

    [Fact]
    public void EachProvince_HasWholeIdentityGroupsInOccupationOrder()
    {
        for (int p = 0; p < DefaultWorld.Provinces.Count; p++)
        {
            int start = DefaultWorld.Provinces.PopStart[p];
            int count = DefaultWorld.Provinces.PopCount[p];
            Assert.Equal(0, count % DataCounts.Occupations);
            Assert.InRange(count / DataCounts.Occupations, 2, 4);
            for (int first = start; first < start + count; first += DataCounts.Occupations)
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    int i = first + o;
                    Assert.Equal(o, DefaultWorld.Pops.Occupation[i]);
                    // One identity per group.
                    Assert.Equal(DefaultWorld.Pops.Culture[first], DefaultWorld.Pops.Culture[i]);
                    Assert.Equal(DefaultWorld.Pops.Language[first], DefaultWorld.Pops.Language[i]);
                    Assert.Equal(DefaultWorld.Pops.Religion[first], DefaultWorld.Pops.Religion[i]);
                }
        }
    }

    [Fact]
    public void MostPeople_ShareTheirNationsCulture()
    {
        long native = 0, all = 0;
        for (int p = 0; p < DefaultWorld.Provinces.Count; p++)
        {
            int nation = DefaultWorld.States.Owner[DefaultWorld.Provinces.State[p]];
            int start = DefaultWorld.Provinces.PopStart[p];
            // The first group in every province is the owner's.
            Assert.Equal(nation, DefaultWorld.Pops.Culture[start]);
            for (int i = start; i < start + DefaultWorld.Provinces.PopCount[p]; i++)
            {
                all += DefaultWorld.Pops.Size[i];
                if (DefaultWorld.Pops.Culture[i] == nation)
                    native += DefaultWorld.Pops.Size[i];
            }
        }
        Assert.InRange(native * 100 / all, 65, 85);
    }

    [Fact]
    public void Majors_OwnStatesOnlyInTheirOwnRegions()
    {
        var regions = new[] { new[] { 0, 1, 2 }, new[] { 7, 8, 9, 10 }, new[] { 21, 22 }, new[] { 12, 13 } };
        var majorRegions = regions.SelectMany(r => r).ToHashSet();
        var used = new bool[DefaultWorld.Regions.Count];
        var owned = new int[DefaultWorld.NationCount];
        for (int s = 0; s < DefaultWorld.States.Count; s++)
        {
            int owner = DefaultWorld.States.Owner[s];
            int region = DefaultWorld.States.Region[s];
            used[region] = true;
            owned[owner]++;
            if (owner < DataCounts.Majors)
                Assert.Contains(region, regions[owner]);
            else
                Assert.DoesNotContain(region, majorRegions); // no two major powers share a region (SPEC-009 §1)
        }
        Assert.All(used, Assert.True);
        // Majors are big: each owns more states than any other nation.
        int largestMinor = owned.Skip(DataCounts.Majors).Max();
        for (int m = 0; m < DataCounts.Majors; m++)
            Assert.True(owned[m] > largestMinor, $"major {m} owns {owned[m]} states; the largest minor owns {largestMinor}");
    }

    [Fact]
    public void Slots_ControlTheMajors_SlotZeroIsHuman()
    {
        for (int slot = 0; slot < DefaultWorld.Slots.Count; slot++)
        {
            Assert.Equal(slot, DefaultWorld.Slots.Nation[slot]);
            Assert.Equal(-1, DefaultWorld.Slots.Corporation[slot]);
            Assert.Equal(slot == 0 ? 1 : 0, DefaultWorld.Slots.IsHuman[slot]);
        }
        Assert.All(DefaultWorld.Regions.Kind, k => Assert.Equal(Sim.Core.Stores.RegionKind.Earth, k));
    }

    [Fact]
    public void Generation_LeavesSimRandomReadyToContinue()
    {
        var a = TestWorldGenerator.Generate(TestData.Static, seed: 2037);
        var b = TestWorldGenerator.Generate(TestData.Static, seed: 2037);

        // The sim continues from the generator's RNG, so it must be in the same place.
        Assert.Equal(a.Random.NextUInt64(), b.Random.NextUInt64());
        Assert.Equal(0, a.Tick);
    }
}
