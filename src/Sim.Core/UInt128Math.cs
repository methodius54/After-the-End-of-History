using System;

namespace Sim.Core
{
    /// <summary>
    /// 128-bit unsigned arithmetic built from 64-bit halves, shared by <see cref="Fixed"/>
    /// and <see cref="SimRandom"/>.
    /// </summary>
    // STOPGAP(SG-004): hand-written 128-bit maths until Sim.Core can use UInt128. See docs/stopgaps.md.
    internal static class UInt128Math
    {
        /// <summary>Full 128-bit product of two 64-bit values, as high and low halves.</summary>
        internal static void Multiply64x64(ulong a, ulong b, out ulong high, out ulong low)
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
        internal static ulong Divide128By32(ulong high, ulong low, uint divisor)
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
        /// Precondition: divisor ≤ 2^63 (true for Fixed, which passes the magnitude of a long).
        /// The remainder stays below the divisor, so it is below 2^63 and shifting it left by
        /// one never overflows.
        /// A larger divisor would need carry handling, which is not implemented, so it throws.
        /// </remarks>
        internal static ulong Divide128By64(ulong high, ulong low, ulong divisor)
        {
            if (divisor > 1UL << 63)
                throw new ArgumentOutOfRangeException(nameof(divisor), "Divisor must be at most 2^63.");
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
