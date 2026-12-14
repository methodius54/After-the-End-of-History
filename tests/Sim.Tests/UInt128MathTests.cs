using Sim.Core;

namespace Sim.Tests;

public class UInt128MathTests
{
    [Fact]
    public void Divide128By64_RejectsDivisorAbove2To63()
    {
        // Above 2^63 the long division would need carry handling it doesn't have.
        Assert.Throws<ArgumentOutOfRangeException>(() => UInt128Math.Divide128By64(0, 1, (1UL << 63) + 1));
        Assert.Equal(1UL, UInt128Math.Divide128By64(0, 1UL << 63, 1UL << 63)); // 2^63 itself is allowed
    }

    [Fact]
    public void Divide128By64_MatchesTheOneBitReference()
    {
        // Edge cases (divisor 1, 2^63, all-ones halves, quotients just below 2^64), then
        // random inputs with divisors of every size. Every quotient must match exactly.
        var cases = new System.Collections.Generic.List<(ulong High, ulong Low, ulong Divisor)>
        {
            (0, 0, 1), (0, ulong.MaxValue, 1), (1, 0, 2), (1UL << 62, 0, 1UL << 63),
            ((1UL << 63) - 1, ulong.MaxValue, 1UL << 63), (0x7FFF_FFFF, ulong.MaxValue, 0x8000_0000),
            (0xFFFF_FFFE, ulong.MaxValue, 0xFFFF_FFFF), (12_345, 67_890, 12_346),
            (0x0000_0001_0000_0000, 0, 0x0000_0001_0000_0001), (0x7FFF_FFFF_FFFF_FFFE, 1, 0x7FFF_FFFF_FFFF_FFFF),
        };
        var random = SimRandom.FromSeed(20261214);
        for (int i = 0; i < 200_000; i++)
        {
            ulong divisor = random.NextUInt64() >> (1 + random.NextInt(63));
            if (divisor == 0)
                divisor = 1;
            ulong high = random.NextUInt64() % divisor;
            ulong low = random.NextUInt64();
            if (i % 4 == 0)
                high = divisor - 1; // quotient near 2^64
            cases.Add((high, low, divisor));
        }
        foreach (var (high, low, divisor) in cases)
            Assert.True(UInt128Math.Divide128By64Reference(high, low, divisor) == UInt128Math.Divide128By64(high, low, divisor),
                $"{high:X} {low:X} / {divisor:X}");
    }
}
