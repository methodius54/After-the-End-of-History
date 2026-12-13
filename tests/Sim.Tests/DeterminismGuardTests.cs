using Sim.Core;

namespace Sim.Tests;

/// <summary>
/// Architecture rule 2: no floating point and no unordered-collection iteration in Sim.Core.
/// The banned-API analyzer (src/Sim.Core/BannedSymbols.txt) catches named APIs at build time;
/// these tests catch what it can't, by scanning the compiled IL.
/// </summary>
public class DeterminismGuardTests
{
    [Fact]
    public void SimCore_HasNoDeterminismViolations()
    {
        var violations = IlScanner.Scan(typeof(SimAssembly).Assembly);

        Assert.True(violations.Count == 0, "Determinism violations in Sim.Core:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void SimScenario_HasNoDeterminismViolations()
    {
        // The data compiler feeds the sim, so it follows the same rules.
        var violations = IlScanner.Scan(typeof(Sim.Scenario.StaticDataCompiler).Assembly);

        Assert.True(violations.Count == 0, "Determinism violations in Sim.Scenario:\n" + string.Join("\n", violations));
    }

    // The tests below check the scanner itself, so a broken scanner can't pass silently.

    [Fact]
    public void Scanner_FlagsFloatingPoint()
    {
        var violations = IlScanner.Scan(typeof(FloatProbe));

        Assert.Contains(violations, v => v.Contains("ldc.r8"));
        Assert.Contains(violations, v => v.Contains("conv.r8"));
        Assert.Contains(violations, v => v.Contains("field of floating-point type"));
        Assert.Contains(violations, v => v.Contains("System.Math.Sqrt"));
        Assert.Contains(violations, v => v.Contains("System.Decimal"));
    }

    [Fact]
    public void Scanner_FlagsDictionaryAndHashSetIteration()
    {
        var violations = IlScanner.Scan(typeof(UnorderedIterationProbe));

        Assert.Contains(violations, v => v.Contains("iterates Dictionary`2"));
        Assert.Contains(violations, v => v.Contains("iterates HashSet`1"));
    }

    [Fact]
    public void Scanner_AcceptsIntegerOnlyCode()
    {
        var violations = IlScanner.Scan(typeof(CleanProbe));

        Assert.Empty(violations);
    }

    private static class FloatProbe
    {
        private static float _scale = 1.5f;

        public static long Halve(long x)
        {
            double d = x * 0.5;
            return (long)(Math.Sqrt(d) + _scale);
        }

        public static decimal Price(long x) => x / 3m;
    }

    private static class UnorderedIterationProbe
    {
        public static int Sum(Dictionary<int, int> map, HashSet<int> set)
        {
            int sum = 0;
            foreach (var pair in map)
                sum += pair.Value;
            foreach (var item in set)
                sum += item;
            return sum;
        }
    }

    private static class CleanProbe
    {
        public static long Total(int[] values, Dictionary<int, int> lookup)
        {
            long total = 0;
            for (int i = 0; i < values.Length; i++)
                total += Math.Max(values[i], 0);
            // Looking up a key is fine; only iterating the dictionary is banned.
            return total + (lookup.TryGetValue(1, out int extra) ? extra : 0);
        }
    }
}
