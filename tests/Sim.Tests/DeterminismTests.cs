using Sim.Core;
using Sim.Core.Commands;

namespace Sim.Tests;

/// <summary>
/// The Phase 0 exit test's determinism half: two runs with the same seed and the same command
/// log produce identical state hashes at every checkpoint over 10 game years.
/// </summary>
public class DeterminismTests
{
    private const int Years = 10;
    private const int Ticks = Years * SimCalendar.TicksPerYear;
    private const int CheckpointInterval = 30;
    /// <summary>Enough for the checks below that only need to see a difference appear.</summary>
    private const int ShortRun = 1_200;

    [Fact]
    public void SameSeedAndCommands_GiveIdenticalHashesForTenYears()
    {
        var log = BuildLog(seedForTraffic: 1);

        ulong[] first = RunAndRecordHashes(worldSeed: 2037, log);
        ulong[] second = RunAndRecordHashes(worldSeed: 2037, log);

        int diverged = FirstDifference(first, second);
        Assert.True(diverged < 0,
            $"Runs diverged at checkpoint {diverged} (tick {(diverged + 1) * CheckpointInterval}).");
    }

    // The test above can only be trusted if a real difference shows up as a mismatch.

    [Fact]
    public void DifferentSeed_GivesDifferentHashes()
    {
        var log = BuildLog(seedForTraffic: 1);
        Assert.True(FirstDifference(RunAndRecordHashes(2037, log, ShortRun), RunAndRecordHashes(2038, log, ShortRun)) >= 0);
    }

    [Fact]
    public void OneChangedCommand_DivergesFromThatPointOn()
    {
        var original = BuildLog(seedForTraffic: 1);
        var changed = BuildLog(seedForTraffic: 1, changeTick: 1_000);

        ulong[] a = RunAndRecordHashes(2037, original, ShortRun);
        ulong[] b = RunAndRecordHashes(2037, changed, ShortRun);

        int diverged = FirstDifference(a, b);
        // Identical up to the change, different from the first checkpoint after it.
        Assert.Equal(1_000 / CheckpointInterval, diverged);
    }

    /// <summary>
    /// Realistic traffic: on some ticks, commands from up to three player slots, a mix of
    /// accepted ones and ones validation rejects (bad pop index, out-of-range value, unknown type).
    /// </summary>
    private static CommandLog BuildLog(ulong seedForTraffic, int changeTick = -1)
    {
        // A separate RNG for building the log, so the traffic doesn't depend on the sim's stream.
        var random = SimRandom.FromSeed(seedForTraffic);
        var log = new CommandLog();
        for (int tick = 0; tick < Ticks; tick++)
        {
            if (!random.Chance(Fixed.FromRatio(1, 5)))
                continue;

            int sequence = 0;
            for (byte slot = 0; slot < 3; slot++)
            {
                int pop = random.NextInt(80_000);
                var wealth = Fixed.FromRaw(random.NextInt(10 * (int)Fixed.Scale + 1));
                if (tick == changeTick && slot == 0)
                    wealth = Fixed.FromInt(10) - wealth + Fixed.FromRaw(1); // a different, still valid value
                log.Add(Command.DebugSetPopWealth(tick, slot, sequence++, pop, wealth));

                switch (random.NextInt(4))
                {
                    case 0: log.Add(Command.DebugSetPopWealth(tick, slot, sequence++, pop: -5, wealth)); break;
                    case 1: log.Add(Command.DebugSetPopWealth(tick, slot, sequence++, pop, Fixed.FromInt(50))); break;
                    case 2: log.Add(new Command(tick, slot, sequence++, (CommandType)777, 1, 2, 3, 4)); break;
                }
            }
        }
        return log;
    }

    private static ulong[] RunAndRecordHashes(ulong worldSeed, CommandLog log, int ticks = Ticks)
    {
        var state = TestWorldGenerator.Generate(TestData.Static, worldSeed);
        var hashes = new ulong[ticks / CheckpointInterval];
        for (int tick = 0; tick < ticks; tick++)
        {
            SimTick.Run(state, log.ForTick(state.Tick));
            if (state.Tick % CheckpointInterval == 0)
                hashes[state.Tick / CheckpointInterval - 1] = StateHash.Compute(state);
        }
        return hashes;
    }

    private static int FirstDifference(ulong[] a, ulong[] b)
    {
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return i;
        }
        return -1;
    }
}
