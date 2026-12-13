using Sim.Core;

namespace Sim.Scenario
{
    /// <summary>
    /// Parses decimal text ("12", "-0.0068", "304414") straight into <see cref="Fixed"/>, digit by
    /// digit, never through <c>double</c>, so the same text gives the same bits on every machine.
    /// At most 4 decimal places: more would be silently lost, so it's an error. No exponents,
    /// thousands separators or percent signs.
    /// </summary>
    public static class FixedParser
    {
        public static bool TryParse(string text, out Fixed value, out string? problem)
        {
            value = Fixed.Zero;
            problem = null;
            if (string.IsNullOrEmpty(text))
            {
                problem = "empty";
                return false;
            }

            int i = 0;
            bool negative = text[0] == '-';
            if (negative)
                i = 1;

            long whole = 0;
            int wholeDigits = 0;
            for (; i < text.Length && text[i] != '.'; i++, wholeDigits++)
            {
                if (!IsDigit(text[i]))
                {
                    problem = "not a decimal number";
                    return false;
                }
                if (whole > (long.MaxValue / Fixed.Scale - 9) / 10)
                {
                    problem = "too large";
                    return false;
                }
                whole = whole * 10 + (text[i] - '0');
            }

            long fraction = 0;
            int fractionDigits = 0;
            if (i < text.Length) // at the '.'
            {
                for (i++; i < text.Length; i++, fractionDigits++)
                {
                    if (!IsDigit(text[i]))
                    {
                        problem = "not a decimal number";
                        return false;
                    }
                    if (fractionDigits == 4)
                    {
                        problem = "more than 4 decimal places";
                        return false;
                    }
                    fraction = fraction * 10 + (text[i] - '0');
                }
                if (fractionDigits == 0)
                {
                    problem = "no digits after the decimal point";
                    return false;
                }
            }

            if (wholeDigits == 0 && fractionDigits == 0)
            {
                problem = "no digits";
                return false;
            }

            for (int d = fractionDigits; d < 4; d++)
                fraction *= 10;

            long raw = whole * Fixed.Scale + fraction;
            value = Fixed.FromRaw(negative ? -raw : raw);
            return true;
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';
    }
}
