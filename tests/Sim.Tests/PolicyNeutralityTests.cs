using System.Runtime.InteropServices;
using Sim.Core;

namespace Sim.Tests;

/// <summary>
/// Policy levers at their default (no subsidy) must change nothing: the state the sim had
/// before the levers existed is reproduced exactly. The full state hash can't show this, since
/// the levers' own fields are in it, so this hashes every field except theirs and compares
/// with the value recorded before step 2.5a.
/// </summary>
public class PolicyNeutralityTests
{
    /// <summary>The policy fields added since the recording (prefixes of their visit names).</summary>
    private static readonly string[] PolicyFields = { "Nations.Subsidy", "Nations.PolicyCost", "Nations.PriceCap", "Nations.PriceFloor", "Nations.Stockpile", "Nations.FloorCost", "Nations.FloorMode" };

    /// <summary>
    /// Seed 2037, 90 ticks, no commands. Recorded on <c>main</c> at a7941fe (before 2.5a) as
    /// 0xCB6D26E3ECFC7183; re-recorded 2026-12-15 for SPEC-019, which is meant to move the
    /// economy (markups now include 0.5 × HHI); re-recorded 2026-12-16 for SPEC-028's quality
    /// references (quality is saved; nothing reads it yet), and again the same day for its sourced
    /// use-per-head figures, and on 2026-12-17 for their 2022 value-added update and for step 3.0's
    /// recalibrated test world, and for step 3.1's incomes (pops' new fields; wages and profit
    /// paid to pops), and for 3.2's budgets (taxes, benefits, pensions), and for 3.4a's labour market (matching, status shares, a quarter of working age not seeking work), and for 3.3a's spending (household purses; the stand-in shrunk by what households buy), and for 3.3b's durables (pops' durable stocks, a new field), and for SPEC-035's price-weighted budget shares, and for SPEC-039's mixed provision (paying buyers served first, pops going private; a new field), and for SPEC-038's substitution of short goods. Update it only for such a change, and say so.
    /// </summary>
    private const ulong RecordedBefore25a = 0x3BB94637BB4F1556UL;

    [Fact]
    public void NoPolicies_GiveTheSameStateAsBeforeTheLeversExisted()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        for (int t = 0; t < 90; t++)
            SimTick.Run(state);
        Assert.Equal(RecordedBefore25a.ToString("X16"), HashWithoutPolicies(state).ToString("X16"));
    }

    internal static ulong HashWithoutPolicies(SimState state)
    {
        var visitor = new Visitor { Hash = StateHash.OffsetBasis };
        SimStateFields.Visit(state, ref visitor);
        return visitor.Hash;
    }

    private struct Visitor : IStateFieldVisitor
    {
        public ulong Hash;

        public void Count(string name, int value) => Hash = StateHash.AddBytes(Hash, BitConverter.GetBytes(value));
        public void Tick(ref int tick) => Hash = StateHash.AddBytes(Hash, BitConverter.GetBytes(tick));

        public void Random(SimRandom random)
        {
            var words = new ulong[SimRandom.StateLength];
            random.CopyStateTo(words);
            Hash = StateHash.AddBytes(Hash, MemoryMarshal.AsBytes(words.AsSpan()));
        }

        public void Array<T>(string name, T[] array) where T : unmanaged
        {
            foreach (var prefix in PolicyFields)
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                    return;
            Hash = StateHash.AddBytes(Hash, BitConverter.GetBytes(array.Length));
            Hash = StateHash.AddBytes(Hash, MemoryMarshal.AsBytes(array.AsSpan()));
        }
    }
}
