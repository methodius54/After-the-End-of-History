using System.Numerics;
using Sim.Core;

namespace Sim.Tests;

public class FixedTests
{
    private static Fixed R(long raw) => Fixed.FromRaw(raw);

    // ---- Construction and display ----

    [Fact]
    public void Construction_UsesFourDecimalPlaces()
    {
        Assert.Equal(10_000, Fixed.One.Raw);
        Assert.Equal(30_000, Fixed.FromInt(3).Raw);
        Assert.Equal(3_333, Fixed.FromRatio(1, 3).Raw);
        Assert.Equal(-3_333, Fixed.FromRatio(-1, 3).Raw);
        Assert.Equal(300, Fixed.FromRatio(3, 100).Raw);
    }

    [Theory]
    [InlineData(15_000, "1.5000")]
    [InlineData(-1, "-0.0001")]
    [InlineData(-25_000, "-2.5000")]
    [InlineData(0, "0.0000")]
    [InlineData(long.MinValue, "-922337203685477.5808")]
    public void ToString_IsInvariantWithFourDecimals(long raw, string expected)
    {
        Assert.Equal(expected, R(raw).ToString());
    }

    [Fact]
    public void ToLongTruncated_RoundsTowardZero()
    {
        Assert.Equal(2, R(27_000).ToLongTruncated());
        Assert.Equal(-2, R(-27_000).ToLongTruncated());
    }

    // ---- Arithmetic: hand-checked cases ----

    [Fact]
    public void AddSubtract_AreExact()
    {
        Assert.Equal(R(37_500), R(15_000) + R(22_500));
        Assert.Equal(R(-7_500), R(15_000) - R(22_500));
        Assert.Equal(R(-15_000), -R(15_000));
    }

    [Fact]
    public void Multiply_HandCheckedCases()
    {
        Assert.Equal(R(33_750), R(15_000) * R(22_500));    // 1.5 × 2.25 = 3.375
        Assert.Equal(R(-33_750), R(-15_000) * R(22_500));
        Assert.Equal(R(33_750), R(-15_000) * R(-22_500));
        Assert.Equal(R(1), R(3) * R(5_000));               // 0.0003 × 0.5 = 0.00015 → 0.0001
        Assert.Equal(R(-1), R(-3) * R(5_000));             // toward zero, not down
        Assert.Equal(R(0), R(1) * R(5_000));               // 0.00005 → 0
        // Big operands (slow path): 1e9 × 1e5 = 1e14.
        Assert.Equal(Fixed.FromInt(100_000_000_000_000), Fixed.FromInt(1_000_000_000) * Fixed.FromInt(100_000));
    }

    [Fact]
    public void Divide_HandCheckedCases()
    {
        Assert.Equal(R(25_000), Fixed.FromInt(10) / Fixed.FromInt(4));   // 2.5
        Assert.Equal(R(3_333), Fixed.One / Fixed.FromInt(3));            // 0.3333
        Assert.Equal(R(-3_333), -Fixed.One / Fixed.FromInt(3));          // toward zero
        // Big numerator (slow path): 9e14 / 3 = 3e14.
        Assert.Equal(Fixed.FromInt(300_000_000_000_000), Fixed.FromInt(900_000_000_000_000) / Fixed.FromInt(3));
    }

    [Fact]
    public void IntegerOperators_MultiplyExactlyAndDivideTowardZero()
    {
        Assert.Equal(R(45_000), R(15_000) * 3L);
        Assert.Equal(R(-3_333), R(-10_000) / 3L);
    }

    // ---- Errors ----

    [Fact]
    public void Overflow_Throws()
    {
        var big = Fixed.FromInt(10_000_000_000); // 1e10
        Assert.Throws<OverflowException>(() => big * big);
        Assert.Throws<OverflowException>(() => Fixed.MaxValue + Fixed.One);
        Assert.Throws<OverflowException>(() => Fixed.MinValue - Fixed.One);
        Assert.Throws<OverflowException>(() => -Fixed.MinValue);
        Assert.Throws<OverflowException>(() => Fixed.MaxValue / R(1));
        Assert.Throws<OverflowException>(() => Fixed.MaxValue * 2L);
        Assert.Throws<OverflowException>(() => Fixed.MinValue / -1L);
        Assert.Throws<OverflowException>(() => Fixed.FromInt(long.MaxValue / 1000));
    }

    [Fact]
    public void MinValueEdges_AreExact()
    {
        // long.MinValue has magnitude exactly 2^63, the largest divisor the slow path sees.
        Assert.Equal(Fixed.One, Fixed.MinValue / Fixed.MinValue);
        Assert.Equal(R(-9_999), Fixed.MaxValue / Fixed.MinValue); // 0.99999... → -0.9999 toward zero
        // A negative result of magnitude 2^63 fits and must not throw.
        Assert.Equal(Fixed.MinValue, Fixed.MinValue * Fixed.One);
        Assert.Equal(Fixed.MinValue, Fixed.MinValue / Fixed.One);
        // Its positive counterpart does not fit.
        Assert.Throws<OverflowException>(() => Fixed.MinValue * -Fixed.One);
        Assert.Throws<OverflowException>(() => Fixed.MinValue / -Fixed.One);
    }

    [Fact]
    public void DivideByZero_Throws()
    {
        Assert.Throws<DivideByZeroException>(() => Fixed.One / Fixed.Zero);
        Assert.Throws<DivideByZeroException>(() => Fixed.One / 0L);
    }

    // ---- Comparison and equality ----

    [Fact]
    public void Comparison_FollowsRawValue()
    {
        Assert.True(R(1) > R(0));
        Assert.True(R(-1) < R(0));
        Assert.True(R(5) <= R(5) && R(5) >= R(5));
        Assert.Equal(R(-5), Fixed.Min(R(-5), R(5)));
        Assert.Equal(R(5), Fixed.Max(R(-5), R(5)));
        Assert.Equal(R(5), Fixed.Abs(R(-5)));
        Assert.Equal(R(0), Fixed.Clamp(R(-3), R(0), R(10)));
        Assert.Equal(R(10), Fixed.Clamp(R(12), R(0), R(10)));
        Assert.Equal(R(7), Fixed.Clamp(R(7), R(0), R(10)));
        Assert.True(R(7).Equals(R(7)));
        Assert.Equal(R(7).GetHashCode(), R(7).GetHashCode());
        Assert.True(R(1).CompareTo(R(2)) < 0);
    }

    // ---- Reference check against exact BigInteger arithmetic ----

    [Fact]
    public void MultiplyAndDivide_MatchExactArithmetic()
    {
        var random = new Random(12345); // test-only; the sim never uses System.Random
        var values = new List<long> { 0, 1, -1, 5_000, -5_000, Fixed.Scale, -Fixed.Scale, uint.MaxValue, (long)uint.MaxValue + 1, long.MaxValue, long.MinValue };
        for (int i = 0; i < 2_000; i++)
            values.Add(RandomRaw(random));

        int checkedPairs = 0;
        for (int i = 0; i < values.Count; i++)
        {
            for (int j = 0; j < 40; j++)
            {
                long a = values[i];
                long b = values[(i * 31 + j * 17) % values.Count];

                CheckAgainstReference(a, b, (x, y) => x * y / Fixed.Scale, () => R(a) * R(b), "*");
                if (b != 0)
                    CheckAgainstReference(a, b, (x, y) => x * Fixed.Scale / y, () => R(a) / R(b), "/");
                checkedPairs++;
            }
        }

        Assert.True(checkedPairs > 80_000);
    }

    /// <summary>A raw value of random magnitude (1 to 63 bits) and sign, so every code path gets exercised.</summary>
    private static long RandomRaw(Random random)
    {
        int bits = random.Next(1, 64);
        long magnitude = random.NextInt64() & (long)((1UL << bits) - 1);
        return random.Next(2) == 0 ? magnitude : -magnitude;
    }

    private static void CheckAgainstReference(long a, long b, Func<BigInteger, BigInteger, BigInteger> reference, Func<Fixed> actual, string op)
    {
        // BigInteger division truncates toward zero, which is the rounding Fixed promises.
        BigInteger expected = reference(a, b);
        bool fits = expected >= long.MinValue && expected <= long.MaxValue;

        if (fits)
            Assert.True((long)expected == actual().Raw, $"{a} {op} {b}: expected raw {expected}, got {actual().Raw}");
        else
            Assert.Throws<OverflowException>(() => actual());
    }

    [Fact]
    public void MulDiv_TruncatesOnceAndIsExactAtTheEnd()
    {
        // 1/3 of 1 unit: 3333 raw (one truncation), where (1 × 1) / 3 also gives 3333.
        Assert.Equal(3333, Fixed.MulDiv(Fixed.One, Fixed.One, Fixed.FromInt(3)).Raw);
        // Large quantities whose raw product needs 128 bits: c × b ÷ c is exactly b.
        Fixed big = Fixed.FromInt(90_000_000_000); // raw 9e14
        Fixed share = Fixed.FromRaw(123_456_789_012);
        Assert.Equal(share, Fixed.MulDiv(big, share, big));
        Assert.Equal(-share, Fixed.MulDiv(-big, share, big));
        Assert.Equal(-share, Fixed.MulDiv(big, share, -big));
        // A cumulative share-out sums to exactly the total.
        Fixed total = Fixed.FromRaw(1_000_003), demand = Fixed.FromRaw(7_777_777);
        Fixed given = Fixed.Zero, cum = Fixed.Zero, before = Fixed.Zero;
        for (int i = 1; i <= 7; i++)
        {
            cum += Fixed.FromRaw(1_111_111);
            Fixed upTo = Fixed.MulDiv(cum, total, demand);
            given += upTo - before;
            before = upTo;
        }
        Assert.Equal(total, given);
        Assert.Throws<DivideByZeroException>(() => Fixed.MulDiv(Fixed.One, Fixed.One, Fixed.Zero));
    }
}
