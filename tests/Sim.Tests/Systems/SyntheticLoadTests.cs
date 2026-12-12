using Sim.Core;
using SyntheticLoad = Sim.Core.Systems.SyntheticLoad; // the test namespace is also called Systems

namespace Sim.Tests.Systems;

// STOPGAP(SG-005): tests for the placeholder workload; delete with SyntheticLoad.
public class SyntheticLoadTests
{
    /// <summary>
    /// Ten game years of synthetic work: nothing overflows, every value stays in range, and the
    /// work hasn't collapsed into something trivial (all values pinned at a limit).
    /// </summary>
    [Fact]
    public void TenYears_StayInRangeAndNonTrivial()
    {
        var state = TestWorldGenerator.Generate(2037);
        for (int day = 0; day < 3_650; day++)
            SimTick.Run(state); // any overflow would throw here

        var ten = Fixed.FromInt(10);
        int wealthInside = 0, militancyInside = 0, consciousnessInside = 0;
        long totalPeople = 0; // long: ~9 billion people overflows an int
        for (int i = 0; i < state.PopCount; i++)
        {
            Assert.InRange(state.PopWealth[i].Raw, 0, ten.Raw);
            Assert.InRange(state.PopMilitancy[i].Raw, 0, ten.Raw);
            Assert.InRange(state.PopConsciousness[i].Raw, 0, ten.Raw);
            Assert.True(state.PopSize[i] >= 1);

            if (IsInside(state.PopWealth[i], ten)) wealthInside++;
            if (IsInside(state.PopMilitancy[i], ten)) militancyInside++;
            if (IsInside(state.PopConsciousness[i], ten)) consciousnessInside++;
            totalPeople += state.PopSize[i];
        }

        // At least a quarter of pops still strictly between the limits on each scale.
        Assert.True(wealthInside > state.PopCount / 4, $"wealth inside: {wealthInside}");
        Assert.True(militancyInside > state.PopCount / 4, $"militancy inside: {militancyInside}");
        Assert.True(consciousnessInside > state.PopCount / 4, $"consciousness inside: {consciousnessInside}");
        Assert.InRange(totalPeople, 8_000_000_000, 10_000_000_000);
    }

    [Fact]
    public void Daily_MovesScratchTowardPopCount()
    {
        var state = TestWorldGenerator.Generate(2037);
        SyntheticLoad.Daily(state);
        // From 0, one step is 10% of the way: 0.1 × pop count.
        Assert.Equal(Fixed.FromInt(state.ProvincePopCount[0]) * Fixed.FromRatio(1, 10), state.ProvinceScratch[0]);
    }

    private static bool IsInside(Fixed value, Fixed max) => value > Fixed.Zero && value < max;
}
