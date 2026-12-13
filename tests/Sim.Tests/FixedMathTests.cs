using System.Numerics;
using Sim.Core;

namespace Sim.Tests;

/// <summary>
/// FixedMath against references: exact integer square roots (BigInteger), and Math.Log,
/// Math.Exp and Math.Pow for the rest. Tests may use double; the sim may not.
/// </summary>
public class FixedMathTests
{
    private static Fixed F(double value) => Fixed.FromRaw((long)Math.Round(value * Fixed.Scale));
    private static double D(Fixed value) => value.Raw / (double)Fixed.Scale;

    /// <summary>Inputs spread over the whole positive range, from 0.0001 to near the maximum.</summary>
    private static IEnumerable<long> PositiveRaws()
    {
        for (long raw = 1; raw <= 100_000; raw += 37) yield return raw;
        for (long raw = 1; raw > 0 && raw < long.MaxValue / 3; raw = raw * 3 + 1) yield return raw;
        var random = SimRandom.FromSeed(7);
        for (int i = 0; i < 2_000; i++) yield return 1 + (long)(random.NextUInt64() >> 1) % (long.MaxValue - 1);
        yield return long.MaxValue;
    }

    // ---- Sqrt ----

    [Fact]
    public void Sqrt_IsTheExactFloor()
    {
        foreach (long raw in PositiveRaws().Append(0))
        {
            // Exact: largest r with r² ≤ raw × 10,000.
            BigInteger expected = IntegerSqrt(new BigInteger(raw) * Fixed.Scale);
            Assert.Equal((long)expected, FixedMath.Sqrt(Fixed.FromRaw(raw)).Raw);
        }
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(2, 1.4142)]
    [InlineData(0.0001, 0.01)]
    [InlineData(1_000_000, 1_000)]
    public void Sqrt_KnownValues(double input, double expected) =>
        Assert.Equal(F(expected), FixedMath.Sqrt(F(input)));

    [Fact]
    public void Sqrt_OfNegative_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedMath.Sqrt(F(-1)));

    // ---- Ln ----

    /// <summary>
    /// Results truncate to 4 places after a tiny interpolation error (about 2 × 10^-6), so a
    /// result can land one step (0.0001) below the truncated true value: allow just over a step.
    /// </summary>
    private const double OneStep = 0.00011;

    [Fact]
    public void Ln_IsWithinOneStep()
    {
        foreach (long raw in PositiveRaws())
        {
            double expected = Math.Log(raw / (double)Fixed.Scale);
            double actual = D(FixedMath.Ln(Fixed.FromRaw(raw)));
            Assert.True(Math.Abs(actual - expected) <= OneStep, $"ln({raw}/10^4): {actual} vs {expected}");
        }
    }

    [Fact]
    public void Ln_KnownValues()
    {
        Assert.Equal(Fixed.Zero, FixedMath.Ln(Fixed.One));
        Assert.Equal(F(0.6931), FixedMath.Ln(F(2)));
        Assert.Equal(F(2.3025), FixedMath.Ln(F(10)));
        Assert.Equal(F(-9.2103), FixedMath.Ln(Fixed.FromRaw(1)));
    }

    [Fact]
    public void Ln_NeverDecreases()
    {
        Fixed previous = FixedMath.Ln(Fixed.FromRaw(1));
        for (long raw = 2; raw < 300_000; raw++)
        {
            Fixed current = FixedMath.Ln(Fixed.FromRaw(raw));
            Assert.True(current >= previous, $"ln fell at raw {raw}");
            previous = current;
        }
    }

    [Fact]
    public void Ln_OfZeroOrNegative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedMath.Ln(Fixed.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedMath.Ln(F(-2)));
    }

    // ---- Exp ----

    [Fact]
    public void Exp_IsWithinTolerance()
    {
        // From -12 to 34.45 in steps of 0.0037: one step absolute for small results,
        // relative 10^-5 for large ones.
        for (long raw = -120_000; raw <= 344_500; raw += 37)
        {
            double expected = Math.Exp(raw / (double)Fixed.Scale);
            double actual = D(FixedMath.Exp(Fixed.FromRaw(raw)));
            double tolerance = Math.Max(OneStep, expected * 1e-5);
            Assert.True(Math.Abs(actual - expected) <= tolerance, $"exp({raw}/10^4): {actual} vs {expected}");
        }
    }

    [Fact]
    public void Exp_KnownValues()
    {
        Assert.Equal(Fixed.One, FixedMath.Exp(Fixed.Zero));
        Assert.Equal(F(2.7182), FixedMath.Exp(Fixed.One));
        Assert.Equal(F(0.3678), FixedMath.Exp(-Fixed.One));
    }

    [Fact]
    public void Exp_NeverDecreases()
    {
        Fixed previous = FixedMath.Exp(F(-12));
        for (long raw = -119_999; raw <= 100_000; raw++)
        {
            Fixed current = FixedMath.Exp(Fixed.FromRaw(raw));
            Assert.True(current >= previous, $"exp fell at raw {raw}");
            previous = current;
        }
    }

    [Fact]
    public void Exp_OutOfRange()
    {
        Assert.Throws<OverflowException>(() => FixedMath.Exp(F(35)));
        Assert.Throws<OverflowException>(() => FixedMath.Exp(Fixed.MaxValue));
        Assert.Equal(Fixed.Zero, FixedMath.Exp(F(-12)));
        Assert.Equal(Fixed.Zero, FixedMath.Exp(Fixed.MinValue));
    }

    // ---- Pow ----

    [Theory]
    [InlineData(2, 10)]
    [InlineData(10, 3)]
    [InlineData(0.004, 0.75)]   // staff ratio at 75% displacement automation (spec 5.3)
    [InlineData(4, -0.3219)]    // learning curve: 2 doublings at a 20% rate (spec 5.8)
    [InlineData(1.5, 2.5)]
    [InlineData(0.9, 30)]
    public void Pow_IsWithinRelativeTolerance(double x, double exponent)
    {
        double expected = Math.Pow(D(F(x)), D(F(exponent)));
        double actual = D(FixedMath.Pow(F(x), F(exponent)));
        double tolerance = Math.Max(0.0002, expected * 1e-4);
        Assert.True(Math.Abs(actual - expected) <= tolerance, $"{x}^{exponent}: {actual} vs {expected}");
    }

    [Fact]
    public void Pow_SpecialCases()
    {
        Assert.Equal(Fixed.One, FixedMath.Pow(F(123.4), Fixed.Zero));
        Assert.Equal(Fixed.One, FixedMath.Pow(Fixed.Zero, Fixed.Zero));
        Assert.Equal(Fixed.Zero, FixedMath.Pow(Fixed.Zero, F(2)));
        Assert.Equal(Fixed.Zero, FixedMath.Pow(F(0.5), Fixed.MaxValue));
        Assert.Throws<OverflowException>(() => FixedMath.Pow(F(10), F(100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedMath.Pow(F(-2), F(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedMath.Pow(Fixed.Zero, F(-1)));
    }

    private static BigInteger IntegerSqrt(BigInteger n)
    {
        if (n == 0) return 0;
        BigInteger x = (BigInteger)Math.Sqrt((double)n);
        while (x * x > n) x--;
        while ((x + 1) * (x + 1) <= n) x++;
        return x;
    }
}
