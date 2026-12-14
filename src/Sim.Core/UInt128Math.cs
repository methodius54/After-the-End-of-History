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
        /// 128-bit ÷ 64-bit divisor, the quotient truncated. Throws if the quotient needs more
        /// than 64 bits.
        /// </summary>
        /// <remarks>
        /// Long division in base 2^32 (Knuth's algorithm D for a two-digit divisor; Hacker's
        /// Delight, <c>divlu</c>): normalise so the divisor's top bit is set, then estimate each
        /// of the two quotient digits from the top digit of the divisor and correct the estimate,
        /// at most twice. Exact, like the one-bit-per-step version it replaced (measured
        /// 2026-12-14: that took ~30% of market clearing, through the cumulative share-out).
        /// <see cref="Divide128By64Reference"/> is kept for the test that compares the two.
        /// Precondition: divisor ≤ 2^63 (true for Fixed, which passes the magnitude of a long).
        /// </remarks>
        internal static ulong Divide128By64(ulong high, ulong low, ulong divisor)
        {
            if (divisor > 1UL << 63)
                throw new ArgumentOutOfRangeException(nameof(divisor), "Divisor must be at most 2^63.");
            if (high >= divisor)
                throw new OverflowException("Fixed-point result out of range.");
            if (high == 0)
                return low / divisor;

            unchecked
            {
                const ulong Base = 1UL << 32;
                int shift = LeadingZeros(divisor);
                divisor <<= shift;
                ulong divisorHigh = divisor >> 32, divisorLow = (uint)divisor;
                ulong numeratorTop = shift == 0 ? high : (high << shift) | (low >> (64 - shift));
                ulong numeratorLow = low << shift;
                ulong digit1 = numeratorLow >> 32, digit0 = (uint)numeratorLow;

                ulong q1 = numeratorTop / divisorHigh;
                ulong rest = numeratorTop - q1 * divisorHigh;
                while (q1 >= Base || q1 * divisorLow > (rest << 32) + digit1)
                {
                    q1--;
                    rest += divisorHigh;
                    if (rest >= Base)
                        break;
                }

                ulong middle = (numeratorTop << 32) + digit1 - q1 * divisor;
                ulong q0 = middle / divisorHigh;
                rest = middle - q0 * divisorHigh;
                while (q0 >= Base || q0 * divisorLow > (rest << 32) + digit0)
                {
                    q0--;
                    rest += divisorHigh;
                    if (rest >= Base)
                        break;
                }
                return (q1 << 32) + q0;
            }
        }

        /// <summary>Number of leading zero bits; value is non-zero.</summary>
        private static int LeadingZeros(ulong value)
        {
            int n = 0;
            if (value <= 0x0000_0000_FFFF_FFFF) { n += 32; value <<= 32; }
            if (value <= 0x0000_FFFF_FFFF_FFFF) { n += 16; value <<= 16; }
            if (value <= 0x00FF_FFFF_FFFF_FFFF) { n += 8; value <<= 8; }
            if (value <= 0x0FFF_FFFF_FFFF_FFFF) { n += 4; value <<= 4; }
            if (value <= 0x3FFF_FFFF_FFFF_FFFF) { n += 2; value <<= 2; }
            if (value <= 0x7FFF_FFFF_FFFF_FFFF) { n += 1; }
            return n;
        }

        /// <summary>
        /// 128-bit ÷ 64-bit divisor by binary long division, one bit per step: the slow,
        /// obviously correct version, kept only for tests to check <see cref="Divide128By64"/>.
        /// Same preconditions.
        /// </summary>
        internal static ulong Divide128By64Reference(ulong high, ulong low, ulong divisor)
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
