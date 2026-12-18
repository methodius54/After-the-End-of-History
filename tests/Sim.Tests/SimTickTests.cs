using Sim.Core;

namespace Sim.Tests;

public class SimTickTests
{
    // ---- Bucket selection ----

    [Theory]
    [InlineData(SimTick.WeeklyBuckets)]
    [InlineData(SimTick.MonthlyBuckets)]
    [InlineData(SimTick.QuarterlyBuckets)]
    [InlineData(SimTick.YearlyBuckets)]
    public void EveryState_RunsExactlyOncePerCycle(int buckets)
    {
        const int stateCount = 501;
        // Any window of `buckets` consecutive ticks, wherever it starts.
        foreach (int firstTick in new[] { 0, 1, 6, 29, 89, 359, 3_599 })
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

    [Fact]
    public void Calendar_PeriodsNest()
    {
        Assert.Equal(SimCalendar.TicksPerQuarter, 3 * SimCalendar.TicksPerMonth);
        Assert.Equal(SimCalendar.TicksPerYear, 4 * SimCalendar.TicksPerQuarter);
        Assert.Equal(SimCalendar.TicksPerYear, 12 * SimCalendar.TicksPerMonth);
    }

    // ---- Run ----

    [Fact]
    public void Run_AdvancesTickByOne()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        SimTick.Run(state);
        SimTick.Run(state);
        Assert.Equal(2, state.Tick);
    }

    [Fact]
    public void Run_OnlyTouchesTodaysBuckets()
    {
        // On tick 0 the weekly and monthly buckets both contain state 0 but not state 1.
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        var wealthBefore = (Fixed[])state.Pops.Wealth.Clone();
        var militancyBefore = (Fixed[])state.Pops.Militancy.Clone();

        SimTick.Run(state);

        Assert.True(ChangedInRange(wealthBefore, state.Pops.Wealth, state, stateId: 0), "state 0 weekly work didn't run");
        Assert.True(ChangedInRange(militancyBefore, state.Pops.Militancy, state, stateId: 0), "state 0 monthly work didn't run");
        Assert.False(ChangedInRange(wealthBefore, state.Pops.Wealth, state, stateId: 1), "state 1 ran weekly work on the wrong day");
        Assert.False(ChangedInRange(militancyBefore, state.Pops.Militancy, state, stateId: 1), "state 1 ran monthly work on the wrong day");
    }

    /// <summary>
    /// Checks Run's bucket loops against the simplest possible schedule: visit every state and
    /// keep the ones whose id matches today's bucket. Any wrong stride or start shows up as a
    /// hash mismatch within one 30-day cycle.
    /// </summary>
    // STOPGAP(SG-005): calls SyntheticLoad directly; rewrite against real systems when it's removed.
    [Fact]
    public void Run_MatchesNaiveSchedule()
    {
        var viaRun = TestWorldGenerator.Generate(TestData.Static, 2037);
        var naive = TestWorldGenerator.Generate(TestData.Static, 2037);

        for (int day = 0; day < 60; day++)
        {
            SimTick.Run(viaRun);

            int tick = naive.Tick;
            Sim.Core.Systems.SyntheticLoad.Daily(naive);
            Sim.Core.Systems.Production.Daily(naive);
            Sim.Core.Systems.Markets.Daily(naive);
            Sim.Core.Systems.Services.Daily(naive);
            Sim.Core.Systems.Spending.Daily(naive);
            Sim.Core.Systems.Incomes.Daily(naive);
            Sim.Core.Systems.NationBudgets.Daily(naive);
            for (int s = 0; s < naive.States.Count; s++)
            {
                if (s % 7 == tick % 7)
                {
                    Sim.Core.Systems.SyntheticLoad.WeeklyState(naive, s);
                    Sim.Core.Systems.Staffing.WeeklyState(naive, s);
                }
            }
            for (int s = 0; s < naive.States.Count; s++)
            {
                if (s % 30 == tick % 30)
                {
                    Sim.Core.Systems.SyntheticLoad.MonthlyState(naive, s);
                    Sim.Core.Systems.Contracts.MonthlyState(naive, s);
                    Sim.Core.Systems.Labour.MonthlyState(naive, s);
                    Sim.Core.Systems.Spending.MonthlyState(naive, s);
                }
            }
            for (int c = 0; c < naive.Corporations.Count; c++)
            {
                if (c % 30 == tick % 30)
                    Sim.Core.Systems.Pricing.MonthlyCorporation(naive, c);
            }
            naive.Tick = tick + 1;

            Assert.True(StateHash.Compute(viaRun) == StateHash.Compute(naive), $"Run diverged from the naive schedule on day {day}");
        }
    }

    [Fact]
    public void Run_AllocatesNothing()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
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
        var a = TestWorldGenerator.Generate(TestData.Static, 2037);
        var b = TestWorldGenerator.Generate(TestData.Static, 2037);
        for (int i = 0; i < 100; i++)
        {
            SimTick.Run(a);
            SimTick.Run(b);
        }
        Assert.Equal(StateHash.Compute(a), StateHash.Compute(b));
    }

    [Fact]
    public void ScratchBuffers_CarryNothingBetweenTicks()
    {
        // SimState.Scratch isn't hashed or saved, which is only safe if every buffer is written
        // before it is read within a tick. Fill them with junk before each tick: the result
        // must match a clean run exactly.
        var clean = TestWorldGenerator.Generate(TestData.Static, 3, new TestWorldConfig { ProvinceCount = 200 });
        var poisoned = TestWorldGenerator.Generate(TestData.Static, 3, new TestWorldConfig { ProvinceCount = 200 });
        var junk = Fixed.FromInt(123_456);
        foreach (var field in typeof(SimScratch).GetFields())
            Assert.True(field.FieldType == typeof(Fixed[]) || field.FieldType == typeof(int[]) || field.FieldType == typeof(int) || field.FieldType == typeof(bool), field.Name); // extend the poisoning if this fails
        for (int i = 0; i < 10; i++)
        {
            foreach (var field in typeof(SimScratch).GetFields())
            {
                if (field.GetValue(poisoned.Scratch) is Fixed[] fixedBuffer)
                    Array.Fill(fixedBuffer, junk);
                else if (field.FieldType == typeof(int))
                    field.SetValue(poisoned.Scratch, 12_345);
                else if (field.FieldType == typeof(bool))
                    field.SetValue(poisoned.Scratch, true); // switches (CountUnits) must not change the sim
                else
                    Array.Fill((int[])field.GetValue(poisoned.Scratch)!, 12_345);
            }
            SimTick.Run(clean);
            SimTick.Run(poisoned);
        }
        Assert.Equal(StateHash.Compute(clean), StateHash.Compute(poisoned));
    }

    private static bool ChangedInRange(Fixed[] before, Fixed[] after, SimState state, int stateId)
    {
        int start = state.States.PopStart[stateId];
        for (int i = start; i < start + state.States.PopCount[stateId]; i++)
        {
            if (before[i] != after[i])
                return true;
        }
        return false;
    }
}
