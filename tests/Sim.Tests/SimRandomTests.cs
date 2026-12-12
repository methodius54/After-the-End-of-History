using System.Numerics;
using Sim.Core;

namespace Sim.Tests;

/// <summary>
/// Expected values come from tests/Sim.Tests/Reference/simrandom_vectors.c (regenerate with the
/// command in its header). Seeding and NextUInt64 are checked against the authors' reference
/// next() functions, copied verbatim. The bounded-draw vectors come from our own C version of
/// Lemire's method using native 128-bit integers: they verify the C# port and its hand-written
/// 128-bit maths, but not our reading of the algorithm itself.
/// </summary>
public class SimRandomTests
{
    [Theory]
    [InlineData(0x0000000000000000UL,
        0xE220A8397B1DCDAFUL, 0x6E789E6AA1B965F4UL, 0x06C45D188009454FUL, 0xF88BB8A8724C81ECUL,
        0x99EC5F36CB75F2B4UL, 0xBF6E1F784956452AUL, 0x1A5F849D4933E6E0UL, 0x6AA594F1262D2D2CUL, 0xBBA5AD4A1F842E59UL, 0xFFEF8375D9EBCACAUL)]
    [InlineData(0x0000000000000001UL,
        0x910A2DEC89025CC1UL, 0xBEEB8DA1658EEC67UL, 0xF893A2EEFB32555EUL, 0x71C18690EE42C90BUL,
        0xB3F2AF6D0FC710C5UL, 0x853B559647364CEAUL, 0x92F89756082A4514UL, 0x642E1C7BC266A3A7UL, 0xB27A48E29A233673UL, 0x24C123126FFDA722UL)]
    [InlineData(0x0123456789ABCDEFUL,
        0x157A3807A48FAA9DUL, 0xD573529B34A1D093UL, 0x2F90B72E996DCCBEUL, 0xA2D419334C4667ECUL,
        0xA2C2A42038D4EC3DUL, 0x05FC25D0738E7B0FUL, 0x625E7BFF938E701EUL, 0x1BA4DDC6FE2B5726UL, 0xDF0A2482AC9254CFUL, 0x3939EDA866ABABE8UL)]
    public void SeedingAndOutput_MatchReferenceImplementation(ulong seed,
        ulong s0, ulong s1, ulong s2, ulong s3,
        ulong n0, ulong n1, ulong n2, ulong n3, ulong n4, ulong n5)
    {
        var random = SimRandom.FromSeed(seed);

        var state = new ulong[SimRandom.StateLength];
        random.CopyStateTo(state);
        Assert.Equal(new[] { s0, s1, s2, s3 }, state);

        foreach (ulong expected in new[] { n0, n1, n2, n3, n4, n5 })
            Assert.Equal(expected, random.NextUInt64());
    }

    [Fact]
    public void NextBelow_MatchesReferenceLemireDraw()
    {
        var random = SimRandom.FromSeed(42);
        (ulong expected, ulong bound)[] draws =
        {
            (0, 1), (0, 2), (2, 3), (6, 7), (9, 10), (7697, 10000), (719260, 1000003),
            (7022439175346172479, 0x8000000000000001), (10760895422300929084, 0xFFFFFFFFFFFFFFFF), (4, 6),
        };

        foreach (var (expected, bound) in draws)
            Assert.Equal(expected, random.NextBelow(bound));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(3UL)]
    [InlineData(6UL)]
    [InlineData(10_000UL)]
    [InlineData(1_000_003UL)]
    [InlineData(0x8000000000000001UL)]
    [InlineData(0xFFFFFFFFFFFFFFFFUL)]
    public void RejectionThreshold_Is2To64ModBound(ulong bound)
    {
        // An off-by-one here would bias results with probability ~2^-64: far too rare for any
        // sampling test to see, so the formula is checked exactly instead.
        var expected = BigInteger.Pow(2, 64) % bound;
        Assert.Equal((ulong)expected, SimRandom.RejectionThreshold(bound));
    }

    [Fact]
    public void SavedState_ContinuesTheSameSequence()
    {
        var original = SimRandom.FromSeed(7);
        for (int i = 0; i < 100; i++)
            original.NextUInt64();

        var state = new ulong[SimRandom.StateLength];
        original.CopyStateTo(state);
        var restored = SimRandom.FromState(state);

        for (int i = 0; i < 1_000; i++)
            Assert.Equal(original.NextUInt64(), restored.NextUInt64());
    }

    [Fact]
    public void FromState_RejectsInvalidState()
    {
        Assert.Throws<ArgumentException>(() => SimRandom.FromState(new ulong[4]));
        Assert.Throws<ArgumentException>(() => SimRandom.FromState(new ulong[] { 1, 2, 3 }));
    }

    [Fact]
    public void InvalidBounds_Throw()
    {
        var random = SimRandom.FromSeed(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextBelow(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(-5));
    }

    [Fact]
    public void NextInt_IsInRangeAndRoughlyUniform()
    {
        var random = SimRandom.FromSeed(99);
        var counts = new int[6];
        const int draws = 60_000;
        for (int i = 0; i < draws; i++)
            counts[random.NextInt(6)]++; // an out-of-range value would throw here

        // Fixed seed, so this can't flake: each face expects 10,000 and must be within 3%.
        foreach (int count in counts)
            Assert.InRange(count, 9_700, 10_300);
    }

    [Fact]
    public void Chance_HitsExpectedRateAndHandlesEdges()
    {
        var random = SimRandom.FromSeed(5);
        int hits = 0;
        for (int i = 0; i < 100_000; i++)
        {
            if (random.Chance(Fixed.FromRatio(3, 10)))
                hits++;
        }
        Assert.InRange(hits, 29_500, 30_500);

        for (int i = 0; i < 1_000; i++)
        {
            Assert.False(random.Chance(Fixed.Zero));
            Assert.False(random.Chance(-Fixed.One));
            Assert.True(random.Chance(Fixed.One));
            Assert.True(random.Chance(Fixed.FromInt(2)));
        }
    }

    [Fact]
    public void Chance_AlwaysConsumesExactlyOneDraw()
    {
        // Chance draws NextBelow(10,000) whatever the probability, so after one Chance call
        // a generator is in the same state as one that called NextBelow(10,000) once.
        foreach (var probability in new[] { Fixed.Zero, Fixed.FromRatio(1, 2), Fixed.One })
        {
            var a = SimRandom.FromSeed(11);
            var b = SimRandom.FromSeed(11);
            a.Chance(probability);
            b.NextBelow((ulong)Fixed.Scale);
            Assert.Equal(a.NextUInt64(), b.NextUInt64());
        }
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentSequences()
    {
        Assert.NotEqual(SimRandom.FromSeed(1).NextUInt64(), SimRandom.FromSeed(2).NextUInt64());
    }
}
