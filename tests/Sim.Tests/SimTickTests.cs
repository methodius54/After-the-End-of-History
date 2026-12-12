using Sim.Core;

namespace Sim.Tests;

public class SimTickTests
{
    // ---- Bucket selection ----

    [Theory]
    [InlineData(SimTick.WeeklyBuckets)]
    [InlineData(SimTick.MonthlyBuckets)]
    public void EveryState_RunsExactlyOncePerCycle(int buckets)
    {
        const int stateCount = 501;
        // Any window of `buckets` consecutive ticks, wherever it starts.
        foreach (int firstTick in new[] { 0, 1, 6, 29, 364, 3_649 })
        {
            var runs = new int[stateCount];
            for (int tick = firstTick; tick < firstTick + buckets; tick++)
            {
                // The same loop shape SimTick.Run uses.
                for (int s = SimTick.FirstStateInBucket(tick, buckets); s < stateCount; s += buckets)
                    runs[s]++;
            }

            Assert.All(runs, count => Assert.Equal(1, count));
        }
    }

    [Fact]
    public void Bucket_IsStateIdModuloBucketCount()
    {
        for (int tick = 0; tick < 100; tick++)
        {
            for (int s = SimTick.FirstStateInBucket(tick, 7); s < 50; s += 7)
                Assert.Equal(tick % 7, s % 7);
        }
    }

    // ---- Run ----

    [Fact]
    public void Run_AdvancesTickByOne()
    {
        var state = TestWorldGenerator.Generate(2037);
        SimTick.Run(state);
        SimTick.Run(state);
        Assert.Equal(2, state.Tick);
    }

    [Fact]
    public void Run_OnlyTouchesTodaysBuckets()
    {
        // On tick 0 the weekly and monthly buckets both contain state 0 but not state 1.
        var state = TestWorldGenerator.Generate(2037);
        var wealthBefore = (Fixed[])state.PopWealth.Clone();
        var militancyBefore = (Fixed[])state.PopMilitancy.Clone();

        SimTick.Run(state);

        Assert.True(ChangedInRange(wealthBefore, state.PopWealth, state, stateId: 0), "state 0 weekly work didn't run");
        Assert.True(ChangedInRange(militancyBefore, state.PopMilitancy, state, stateId: 0), "state 0 monthly work didn't run");
        Assert.False(ChangedInRange(wealthBefore, state.PopWealth, state, stateId: 1), "state 1 ran weekly work on the wrong day");
        Assert.False(ChangedInRange(militancyBefore, state.PopMilitancy, state, stateId: 1), "state 1 ran monthly work on the wrong day");
    }

    [Fact]
    public void Run_AllocatesNothing()
    {
        var state = TestWorldGenerator.Generate(2037);
        for (int i = 0; i < 30; i++)
            SimTick.Run(state); // warm up every bucket, so JIT compilation isn't counted

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
            SimTick.Run(state);
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    [Fact]
    public void SameSeed_GivesSameHashAfterRunning()
    {
        // A quick check; the full 10-year determinism test is Phase 0 step 7.
        var a = TestWorldGenerator.Generate(2037);
        var b = TestWorldGenerator.Generate(2037);
        for (int i = 0; i < 100; i++)
        {
            SimTick.Run(a);
            SimTick.Run(b);
        }
        Assert.Equal(StateHash.Compute(a), StateHash.Compute(b));
    }

    private static bool ChangedInRange(Fixed[] before, Fixed[] after, SimState state, int stateId)
    {
        int start = state.StatePopStart[stateId];
        for (int i = start; i < start + state.StatePopCount[stateId]; i++)
        {
            if (before[i] != after[i])
                return true;
        }
        return false;
    }
}
