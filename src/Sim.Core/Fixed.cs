using System;
using System.Globalization;

namespace Sim.Core
{
    /// <summary>
    /// A deterministic fixed-point number: a <see cref="long"/> holding the value times
    /// <see cref="Scale"/> (10,000), so 4 decimal places. Use it for every fractional value
    /// in the sim instead of float or double (architecture rule 2).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Java contrast:</b> this is a <c>struct</c>, a value type. Assigning it copies the
    /// 8-byte value, an array of them holds the numbers inline (no per-element objects),
    /// and it can never be null. Java has no equivalent yet; the closest is a raw
    /// <c>long</c>. <c>readonly</c> means no field can change after construction.
    /// C# also lets us overload operators, so the sim can write <c>a * b</c>.
    /// </para>
    /// <para>
    /// <b>Range:</b> about ±922 trillion (±9.2 × 10^14), with steps of 0.0001.
    /// Every operation throws <see cref="OverflowException"/> rather than silently
    /// wrapping around, so an absurd value fails loudly instead of corrupting the game.
    /// </para>
    /// <para>
    /// <b>Rounding:</b> multiplication and division truncate toward zero, like C# integer
    /// division. For example 0.0003 × 0.5 = 0.0001 and -0.0003 × 0.5 = -0.0001.
    /// </para>
    /// </remarks>
    public readonly struct Fixed : IEquatable<Fixed>, IComparable<Fixed>
    {
        /// <summary>Raw units per 1.0.</summary>
        public const long Scale = 10_000;

        /// <summary>The stored value: the real value times <see cref="Scale"/>.</summary>
        public readonly long Raw;

        public static readonly Fixed Zero = new Fixed(0);
        public static readonly Fixed One = new Fixed(Scale);
        public static readonly Fixed MaxValue = new Fixed(long.MaxValue);
        public static readonly Fixed MinValue = new Fixed(long.MinValue);

        private Fixed(long raw)
        {
            Raw = raw;
        }

        // ---- Construction ----

        /// <summary>From raw units: <c>FromRaw(15_000)</c> is 1.5.</summary>
        public static Fixed FromRaw(long raw) => new Fixed(raw);

        /// <summary>From a whole number: <c>FromInt(3)</c> is 3.0.</summary>
        public static Fixed FromInt(long whole) => new Fixed(checked(whole * Scale));

        /// <summary>
        /// From a fraction, truncated toward zero: <c>FromRatio(1, 3)</c> is 0.3333.
        /// Use this for constants (e.g. a rate of 3/100) instead of a decimal literal.
        /// </summary>
        public static Fixed FromRatio(long numerator, long denominator) =>
            FromInt(numerator) / FromInt(denominator);

        // ---- Conversion ----

        /// <summary>The whole-number part, truncated toward zero: 2.7 → 2, -2.7 → -2.</summary>
        public long ToLongTruncated() => Raw / Scale;

        /// <summary>
        /// Invariant text with all 4 decimals, e.g. "-1.2500". For display, logs and tests,
        /// not for hot paths (it allocates a string).
        /// </summary>
        public override string ToString()
        {
            ulong magnitude = Magnitude(Raw);
            string whole = (magnitude / Scale).ToString(CultureInfo.InvariantCulture);
            string fraction = (magnitude % Scale).ToString("D4", CultureInfo.InvariantCulture);
            return (Raw < 0 ? "-" : "") + whole + "." + fraction;
        }

        // ---- Arithmetic ----

        public static Fixed operator +(Fixed a, Fixed b) => new Fixed(checked(a.Raw + b.Raw));

        public static Fixed operator -(Fixed a, Fixed b) => new Fixed(checked(a.Raw - b.Raw));

        public static Fixed operator -(Fixed a) => new Fixed(checked(-a.Raw));

        /// <summary>Fixed × whole number, exact (no rounding). E.g. a per-capita value × a pop size.</summary>
        public static Fixed operator *(Fixed a, long b) => new Fixed(checked(a.Raw * b));

        /// <summary>Fixed ÷ whole number, truncated toward zero.</summary>
        public static Fixed operator /(Fixed a, long b)
        {
            if (b == 0)
                throw new DivideByZeroException();
            if (a.Raw == long.MinValue && b == -1)
                throw new OverflowException();
            return new Fixed(a.Raw / b);
        }

        /// <summary>Fixed × Fixed, truncated toward zero. Throws on overflow.</summary>
        public static Fixed operator *(Fixed a, Fixed b)
        {
            bool negative = (a.Raw < 0) != (b.Raw < 0);
            ulong x = Magnitude(a.Raw);
            ulong y = Magnitude(b.Raw);

            ulong quotient;
            if ((x | y) <= uint.MaxValue)
            {
                // Fast path: both fit in 32 bits, so the product fits in 64.
                quotient = x * y / Scale;
            }
            else
            {
                Multiply64x64(x, y, out ulong high, out ulong low);
                quotient = Divide128By32(high, low, (uint)Scale);
            }

            return new Fixed(ApplySign(quotient, negative));
        }

        /// <summary>Fixed ÷ Fixed, truncated toward zero. Throws on overflow or division by zero.</summary>
        public static Fixed operator /(Fixed a, Fixed b)
        {
            if (b.Raw == 0)
                throw new DivideByZeroException();

            bool negative = (a.Raw < 0) != (b.Raw < 0);
            ulong x = Magnitude(a.Raw);
            ulong y = Magnitude(b.Raw);

            // Result = x * Scale / y, with x * Scale computed in 128 bits.
            Multiply64x64(x, (ulong)Scale, out ulong high, out ulong low);
            ulong quotient = high == 0
                ? low / y                       // fast path: numerator fits in 64 bits
                : Divide128By64(high, low, y);

            return new Fixed(ApplySign(quotient, negative));
        }

        public static Fixed Abs(Fixed a) => a.Raw < 0 ? -a : a;

        public static Fixed Min(Fixed a, Fixed b) => a.Raw <= b.Raw ? a : b;

        public static Fixed Max(Fixed a, Fixed b) => a.Raw >= b.Raw ? a : b;

        // ---- Comparison and equality ----

        public static bool operator ==(Fixed a, Fixed b) => a.Raw == b.Raw;
        public static bool operator !=(Fixed a, Fixed b) => a.Raw != b.Raw;
        public static bool operator <(Fixed a, Fixed b) => a.Raw < b.Raw;
        public static bool operator >(Fixed a, Fixed b) => a.Raw > b.Raw;
        public static bool operator <=(Fixed a, Fixed b) => a.Raw <= b.Raw;
        public static bool operator >=(Fixed a, Fixed b) => a.Raw >= b.Raw;

        public bool Equals(Fixed other) => Raw == other.Raw;

        /// <remarks>Takes <c>object</c>, so calling it boxes. Use <c>==</c> in sim code.</remarks>
        public override bool Equals(object? obj) => obj is Fixed other && Raw == other.Raw;

        /// <remarks>
        /// Required alongside Equals. Computed directly from the bits so it's the same in
        /// every process. Never use hash codes in sim logic (see BannedSymbols.txt).
        /// </remarks>
        public override int GetHashCode() => unchecked((int)Raw ^ (int)(Raw >> 32));

        public int CompareTo(Fixed other) => Raw.CompareTo(other.Raw);

        // ---- 128-bit helpers (netstandard2.1 has no Int128 or 64-bit Math.BigMul) ----
        // STOPGAP(SG-004): hand-written 128-bit maths until Sim.Core can use UInt128. See docs/stopgaps.md.

        /// <summary>|value| as unsigned. Works for long.MinValue, whose magnitude is 2^63.</summary>
        private static ulong Magnitude(long value) => value < 0 ? unchecked((ulong)-value) : (ulong)value;

        /// <summary>Turns an unsigned magnitude back into a signed raw value, or throws if it doesn't fit.</summary>
        private static long ApplySign(ulong magnitude, bool negative)
        {
            if (negative)
            {
                if (magnitude > 1UL << 63)
                    throw new OverflowException("Fixed-point result out of range.");
                return unchecked(-(long)magnitude); // 2^63 wraps to long.MinValue, which is correct
            }

            if (magnitude > long.MaxValue)
                throw new OverflowException("Fixed-point result out of range.");
            return (long)magnitude;
        }

        /// <summary>Full 128-bit product of two 64-bit values, as high and low halves.</summary>
        private static void Multiply64x64(ulong a, ulong b, out ulong high, out ulong low)
        {
            // Schoolbook multiplication on 32-bit halves; none of these products can overflow.
            ulong aLow = (uint)a, aHigh = a >> 32;
            ulong bLow = (uint)b, bHigh = b >> 32;

            ulong lowLow = aLow * bLow;
            ulong lowHigh = aLow * bHigh;
            ulong highLow = aHigh * bLow;
            ulong highHigh = aHigh * bHigh;

            ulong middle = (lowLow >> 32) + (uint)lowHigh + (uint)highLow;
            low = (middle << 32) | (uint)lowLow;
            high = highHigh + (lowHigh >> 32) + (highLow >> 32) + (middle >> 32);
        }

        /// <summary>128-bit ÷ 32-bit divisor, in two 64-bit steps. Throws if the quotient needs more than 64 bits.</summary>
        private static ulong Divide128By32(ulong high, ulong low, uint divisor)
        {
            if (high >= divisor)
                throw new OverflowException("Fixed-point result out of range.");

            // high < divisor < 2^32, so each partial numerator fits in 64 bits.
            ulong upper = (high << 32) | (low >> 32);
            ulong upperQuotient = upper / divisor;
            ulong remainder = upper % divisor;

            ulong lower = (remainder << 32) | (uint)low;
            return (upperQuotient << 32) | (lower / divisor);
        }

        /// <summary>
        /// 128-bit ÷ 64-bit divisor by binary long division (one bit per step). Slow path,
        /// only for very large numerators. Throws if the quotient needs more than 64 bits.
        /// </summary>
        /// <remarks>
        /// The divisor is the magnitude of a long, so it is at most 2^63. The remainder stays
        /// below the divisor, so it is below 2^63 and shifting it left by one never overflows.
        /// (A general 128 ÷ 64 division would need to handle that carry.)
        /// </remarks>
        private static ulong Divide128By64(ulong high, ulong low, ulong divisor)
        {
            if (high >= divisor)
                throw new OverflowException("Fixed-point result out of range.");

            ulong remainder = high;
            ulong quotient = 0;
            for (int bit = 63; bit >= 0; bit--)
            {
                // Bring down the next numerator bit; subtract the divisor if it now fits.
                remainder = (remainder << 1) | ((low >> bit) & 1);
                quotient <<= 1;
                if (remainder >= divisor)
                {
                    remainder -= divisor;
                    quotient |= 1;
                }
            }
            return quotient;
        }
    }
}
