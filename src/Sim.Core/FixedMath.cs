using System;

namespace Sim.Core
{
    /// <summary>
    /// Deterministic square root, natural log, exponential and power for <see cref="Fixed"/>
    /// (spec section 2.4). Integer arithmetic and constant lookup tables only, so every machine
    /// gets the same bits (architecture rule 2).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>How:</b> <see cref="Sqrt"/> is exact (floor of the true root). <see cref="Ln"/> and
    /// <see cref="Exp"/> split the input into a power of two and a small remainder, read the
    /// remainder from a 257-entry table and interpolate linearly. They work internally at 9
    /// decimal places and truncate to <see cref="Fixed"/>'s 4 at the end, so results are
    /// within one step (0.0001) of the true value, or within about 10^-5 relative for large
    /// results. Linear interpolation errs by about 2 × 10^-6, so a result can occasionally
    /// truncate one step below the true value's own truncation. <see cref="Pow"/> chains the internal log and exponential without
    /// rounding in between.
    /// </para>
    /// <para>
    /// <b>Ranges:</b> callers clamp inputs to the range the formula documents first. Out of
    /// range, these throw rather than return a made-up value: <see cref="Ln"/> of zero or less,
    /// <see cref="Sqrt"/> of a negative, and any result too large for <see cref="Fixed"/>.
    /// </para>
    /// <para>
    /// <b>C# note:</b> the tables are <c>static readonly long[]</c>: built once when the class
    /// is first used (like a Java static initialiser) and never changed, so they don't
    /// allocate during a tick.
    /// </para>
    /// </remarks>
    public static class FixedMath
    {
        /// <summary>Internal precision: 9 decimal places.</summary>
        private const long Scale9 = 1_000_000_000;

        /// <summary>From 9 to 4 decimal places.</summary>
        private const long Scale9To4 = Scale9 / Fixed.Scale;

        /// <summary>ln 2 at 9 decimal places.</summary>
        private const long Ln2_9 = 693_147_181;

        /// <summary>ln 10,000 at 9 decimal places: converts ln(raw) to ln(value).</summary>
        private const long LnScale_9 = 9_210_340_372;

        /// <summary>Largest input to the internal exponential whose result still fits in <see cref="Fixed"/>.</summary>
        private const long MaxExpInput_9 = 34_457_000_000;

        /// <summary>Below this, e^x is under 0.00005 and truncates to zero.</summary>
        private const long MinExpInput_9 = -11_000_000_000;

        private const int TableBits = 8;         // 256 intervals
        private const int InterpolationBits = 24; // position within an interval

        // ---- Square root ----

        /// <summary>
        /// √<paramref name="x"/>, truncated toward zero (the exact floor at 4 decimal places).
        /// Throws <see cref="ArgumentOutOfRangeException"/> if <paramref name="x"/> is negative.
        /// </summary>
        public static Fixed Sqrt(Fixed x)
        {
            if (x.Raw < 0)
                throw new ArgumentOutOfRangeException(nameof(x), "Square root of a negative number.");

            // Result raw r = floor(sqrt(x.Raw × Scale)). With a = floor(sqrt(x.Raw)), r lies in
            // [100a, 100a + 99] because sqrt(Scale) = 100. Binary-search that range, comparing
            // squares in 128 bits, so even the largest inputs are exact without overflow.
            ulong raw = (ulong)x.Raw;
            UInt128Math.Multiply64x64(raw, (ulong)Fixed.Scale, out ulong targetHigh, out ulong targetLow);

            ulong low = IntegerSqrt(raw) * 100;
            ulong high = low + 99;
            while (low < high)
            {
                ulong mid = low + (high - low + 1) / 2;
                UInt128Math.Multiply64x64(mid, mid, out ulong squareHigh, out ulong squareLow);
                bool fits = squareHigh < targetHigh || (squareHigh == targetHigh && squareLow <= targetLow);
                if (fits)
                    low = mid;
                else
                    high = mid - 1;
            }

            return Fixed.FromRaw((long)low);
        }

        // ---- Logarithm and exponential ----

        /// <summary>
        /// The natural logarithm of <paramref name="x"/>. Throws
        /// <see cref="ArgumentOutOfRangeException"/> if <paramref name="x"/> is zero or negative.
        /// The smallest positive input, 0.0001, gives about -9.2103.
        /// </summary>
        public static Fixed Ln(Fixed x) => Fixed.FromRaw(Ln9(x) / Scale9To4);

        /// <summary>
        /// e to the power <paramref name="x"/>. Throws <see cref="OverflowException"/> above
        /// about 34.45, where the result no longer fits in <see cref="Fixed"/>. Inputs below
        /// about -9.9 give zero.
        /// </summary>
        public static Fixed Exp(Fixed x)
        {
            // Range checks first, so the conversion to 9 places can't overflow.
            if (x.Raw > MaxExpInput_9 / Scale9To4)
                throw new OverflowException("Exponential result out of range.");
            if (x.Raw < MinExpInput_9 / Scale9To4)
                return Fixed.Zero;
            return Exp9(x.Raw * Scale9To4);
        }

        /// <summary>
        /// <paramref name="x"/> to the power <paramref name="exponent"/>, for x ≥ 0, computed as
        /// e^(exponent × ln x). 0 to a positive power is 0 and anything to the power 0 is 1.
        /// Throws <see cref="ArgumentOutOfRangeException"/> for a negative base, or a zero base
        /// with a negative exponent, and <see cref="OverflowException"/> if the result is too large.
        /// </summary>
        public static Fixed Pow(Fixed x, Fixed exponent)
        {
            if (x.Raw < 0)
                throw new ArgumentOutOfRangeException(nameof(x), "Power of a negative base.");
            if (exponent.Raw == 0)
                return Fixed.One;
            if (x.Raw == 0)
            {
                if (exponent.Raw < 0)
                    throw new ArgumentOutOfRangeException(nameof(x), "Zero to a negative power.");
                return Fixed.Zero;
            }

            // ln x at 9 places × exponent at 4 places ÷ 10^4, in 128 bits. Saturates instead of
            // overflowing: Exp9 turns a huge positive input into an overflow and a huge negative
            // one into zero.
            long product9 = MultiplyDivideSaturating(Ln9(x), exponent.Raw, (uint)Fixed.Scale);
            return Exp9(product9);
        }

        /// <summary>ln x at 9 decimal places.</summary>
        private static long Ln9(Fixed x)
        {
            if (x.Raw <= 0)
                throw new ArgumentOutOfRangeException(nameof(x), "Logarithm of zero or a negative number.");

            // raw = 2^e × (1 + f) with f in [0, 1), so ln(raw) = e × ln 2 + ln(1 + f).
            ulong raw = (ulong)x.Raw;
            int e = HighestBit(raw);
            ulong remainder = raw - (1UL << e);

            // f as a 32-bit fraction: the top 8 bits pick the table interval, the rest interpolate.
            ulong fraction32 = e <= 32 ? remainder << (32 - e) : remainder >> (e - 32);
            long lnMantissa = Interpolate(LnTable, fraction32);

            return e * Ln2_9 + lnMantissa - LnScale_9;
        }

        /// <summary>e^y for y at 9 decimal places, as a <see cref="Fixed"/>.</summary>
        private static Fixed Exp9(long y9)
        {
            if (y9 > MaxExpInput_9)
                throw new OverflowException("Exponential result out of range.");
            if (y9 < MinExpInput_9)
                return Fixed.Zero;

            // y = k × ln 2 + r with r in [0, ln 2), so e^y = 2^k × e^r.
            long k = y9 / Ln2_9;
            long r9 = y9 - k * Ln2_9;
            if (r9 < 0) // floor, not truncation, for negative y
            {
                k--;
                r9 += Ln2_9;
            }

            // r as a 32-bit fraction of ln 2, then the table gives e^r at 9 places (1 to 2).
            ulong fraction32 = ((ulong)r9 << 32) / Ln2_9;
            ulong expR9 = (ulong)Interpolate(ExpTable, fraction32);

            if (k >= 0)
            {
                // e^r × 2^k at 9 places, then to 4 places: 128-bit, throws if it doesn't fit.
                UInt128Math.Multiply64x64(expR9, 1UL << (int)k, out ulong high, out ulong low);
                ulong raw = UInt128Math.Divide128By32(high, low, (uint)Scale9To4);
                if (raw > long.MaxValue)
                    throw new OverflowException("Exponential result out of range.");
                return Fixed.FromRaw((long)raw);
            }

            return Fixed.FromRaw((long)(expR9 / ((ulong)Scale9To4 << (int)-k)));
        }

        /// <summary>Linear interpolation in a 257-entry table, at a 32-bit fraction of its range.</summary>
        private static long Interpolate(long[] table, ulong fraction32)
        {
            int index = (int)(fraction32 >> InterpolationBits);
            long within = (long)(fraction32 & ((1UL << InterpolationBits) - 1));
            long start = table[index];
            long step = table[index + 1] - start;
            return start + ((step * within) >> InterpolationBits);
        }

        /// <summary>
        /// <paramref name="a"/> × <paramref name="b"/> ÷ <paramref name="divisor"/>, truncated toward
        /// zero, in 128 bits. Results beyond the range of <c>long</c> saturate to its limits.
        /// </summary>
        private static long MultiplyDivideSaturating(long a, long b, uint divisor)
        {
            bool negative = (a < 0) != (b < 0);
            ulong x = a < 0 ? unchecked((ulong)-a) : (ulong)a;
            ulong y = b < 0 ? unchecked((ulong)-b) : (ulong)b;
            UInt128Math.Multiply64x64(x, y, out ulong high, out ulong low);
            if (high >= divisor) // the quotient would need more than 64 bits
                return negative ? long.MinValue : long.MaxValue;
            ulong quotient = UInt128Math.Divide128By32(high, low, divisor);
            if (quotient > long.MaxValue)
                return negative ? long.MinValue : long.MaxValue;
            return negative ? -(long)quotient : (long)quotient;
        }

        // ---- Integer helpers ----

        /// <summary>Index of the highest set bit (n must be non-zero).</summary>
        private static int HighestBit(ulong n)
        {
            int bit = 0;
            if (n >= 1UL << 32) { n >>= 32; bit += 32; }
            if (n >= 1UL << 16) { n >>= 16; bit += 16; }
            if (n >= 1UL << 8) { n >>= 8; bit += 8; }
            if (n >= 1UL << 4) { n >>= 4; bit += 4; }
            if (n >= 1UL << 2) { n >>= 2; bit += 2; }
            if (n >= 1UL << 1) { bit += 1; }
            return bit;
        }

        /// <summary>floor(√n), digit by digit in base 4.</summary>
        private static ulong IntegerSqrt(ulong n)
        {
            ulong result = 0;
            ulong bit = 1UL << 62;
            while (bit > n)
                bit >>= 2;
            while (bit != 0)
            {
                if (n >= result + bit)
                {
                    n -= result + bit;
                    result = (result >> 1) + bit;
                }
                else
                {
                    result >>= 1;
                }
                bit >>= 2;
            }
            return result;
        }

        // ---- Tables (generated once with exact decimal arithmetic, rounded to 9 places) ----

        /// <summary>ln(1 + i/256) × 10^9 for i = 0..256.</summary>
        private static readonly long[] LnTable =
        {
            0, 3898640, 7782140, 11650617, 15504187, 19342963, 23167059, 26976588,
            30771659, 34552382, 38318864, 42071214, 45809536, 49533935, 53244515, 56941376,
            60624622, 64294351, 67950662, 71593653, 75223421, 78840062, 82443669, 86034337,
            89612159, 93177225, 96729626, 100269453, 103796794, 107311736, 110814366, 114304771,
            117783036, 121249244, 124703479, 128145823, 131576358, 134995165, 138402323, 141797912,
            145182010, 148554694, 151916042, 155266129, 158605030, 161932820, 165249573, 168555361,
            171850257, 175134332, 178407657, 181670303, 184922338, 188163832, 191394853, 194615468,
            197825743, 201025746, 204215541, 207395194, 210564769, 213724329, 216873938, 220013658,
            223143551, 226263679, 229374101, 232474879, 235566071, 238647738, 241719937, 244782726,
            247836164, 250880306, 253915210, 256940931, 259957524, 262965046, 265963548, 268953087,
            271933715, 274905486, 277868451, 280822663, 283768173, 286705033, 289633293, 292553003,
            295464213, 298366973, 301261331, 304147335, 307025035, 309894478, 312755710, 315608779,
            318453731, 321290612, 324119469, 326940345, 329753286, 332558337, 335355542, 338144944,
            340926587, 343700514, 346466767, 349225390, 351976423, 354719909, 357455889, 360184404,
            362905494, 365619200, 368325561, 371024618, 373716410, 376400975, 379078353, 381748581,
            384411699, 387067743, 389716751, 392358761, 394993808, 397621931, 400243164, 402857545,
            405465108, 408065890, 410659925, 413247249, 415827895, 418401899, 420969295, 423530116,
            426084395, 428632167, 431173465, 433708320, 436236767, 438758836, 441274561, 443783972,
            446287103, 448783983, 451274644, 453759117, 456237433, 458709623, 461175715, 463635741,
            466089730, 468537712, 470979715, 473415770, 475845905, 478270148, 480688529, 483101076,
            485507816, 487908777, 490303988, 492693475, 495077267, 497455389, 499827870, 502194735,
            504556011, 506911724, 509261902, 511606569, 513945751, 516279474, 518607764, 520930646,
            523248144, 525560284, 527867090, 530168587, 532464799, 534755751, 537041466, 539321969,
            541597282, 543867431, 546132438, 548392326, 550647118, 552896838, 555141508, 557381150,
            559615788, 561845443, 564070138, 566289895, 568504735, 570714681, 572919754, 575119974,
            577315365, 579505946, 581691740, 583872766, 586049045, 588220599, 590387447, 592549610,
            594707108, 596859961, 599008190, 601151813, 603290851, 605425324, 607555250, 609680650,
            611801541, 613917944, 616029877, 618137360, 620240410, 622339046, 624433288, 626523153,
            628608659, 630689826, 632766670, 634839209, 636907462, 638971446, 641031179, 643086679,
            645137961, 647185045, 649227947, 651266683, 653301272, 655331730, 657358073, 659380318,
            661398482, 663412582, 665422633, 667428651, 669430654, 671428657, 673422675, 675412726,
            677398824, 679380985, 681359225, 683333559, 685304003, 687270572, 689233281, 691192146,
            693147181,
        };

        /// <summary>e^(i/256 × ln 2) × 10^9 for i = 0..256.</summary>
        private static readonly long[] ExpTable =
        {
            1000000000, 1002711275, 1005429901, 1008155898, 1010889286, 1013630085, 1016378315, 1019133996,
            1021897149, 1024667793, 1027445949, 1030231638, 1033024879, 1035825694, 1038634102, 1041450125,
            1044273782, 1047105096, 1049944086, 1052790773, 1055645178, 1058507323, 1061377227, 1064254913,
            1067140401, 1070033712, 1072934868, 1075843889, 1078760798, 1081685615, 1084618362, 1087559061,
            1090507733, 1093464399, 1096429082, 1099401803, 1102382583, 1105371446, 1108368412, 1111373503,
            1114386743, 1117408152, 1120437752, 1123475567, 1126521619, 1129575929, 1132638520, 1135709414,
            1138788635, 1141876204, 1144972144, 1148076479, 1151189230, 1154310421, 1157440074, 1160578212,
            1163724859, 1166880037, 1170043770, 1173216080, 1176396992, 1179586527, 1182784711, 1185991566,
            1189207115, 1192431383, 1195664392, 1198906167, 1202156731, 1205416109, 1208684324, 1211961399,
            1215247360, 1218542230, 1221846033, 1225158794, 1228480536, 1231811285, 1235151064, 1238499898,
            1241857812, 1245224830, 1248600977, 1251986278, 1255380757, 1258784440, 1262197350, 1265619515,
            1269050957, 1272491703, 1275941778, 1279401208, 1282870016, 1286348230, 1289835873, 1293332973,
            1296839555, 1300355643, 1303881265, 1307416446, 1310961212, 1314515588, 1318079601, 1321653278,
            1325236643, 1328829724, 1332432547, 1336045138, 1339667524, 1343299731, 1346941786, 1350593716,
            1354255547, 1357927306, 1361609021, 1365300717, 1369002423, 1372714165, 1376435971, 1380167867,
            1383909882, 1387662042, 1391424376, 1395196910, 1398979673, 1402772691, 1406575994, 1410389608,
            1414213562, 1418047884, 1421892602, 1425747744, 1429613338, 1433489413, 1437375997, 1441273119,
            1445180807, 1449099090, 1453027996, 1456967554, 1460917794, 1464878744, 1468850433, 1472832891,
            1476826146, 1480830228, 1484845166, 1488870990, 1492907728, 1496955412, 1501014070, 1505083732,
            1509164428, 1513256187, 1517359041, 1521473019, 1525598151, 1529734467, 1533881998, 1538040774,
            1542210825, 1546392183, 1550584878, 1554788940, 1559004400, 1563231290, 1567469640, 1571719481,
            1575980845, 1580253763, 1584538265, 1588834384, 1593142151, 1597461598, 1601792756, 1606135656,
            1610490332, 1614856814, 1619235135, 1623625327, 1628027422, 1632441452, 1636867450, 1641305448,
            1645755478, 1650217574, 1654691768, 1659178092, 1663676580, 1668187265, 1672710180, 1677245357,
            1681792831, 1686352633, 1690924799, 1695509361, 1700106354, 1704715810, 1709337763, 1713972248,
            1718619298, 1723278948, 1727951231, 1732636182, 1737333835, 1742044225, 1746767386, 1751503353,
            1756252160, 1761013843, 1765788436, 1770575974, 1775376493, 1780190027, 1785016611, 1789856282,
            1794709075, 1799575025, 1804454168, 1809346539, 1814252176, 1819171112, 1824103385, 1829049031,
            1834008086, 1838980587, 1843966569, 1848966070, 1853979125, 1859005772, 1864046048, 1869099990,
            1874167634, 1879249018, 1884344179, 1889453154, 1894575982, 1899712698, 1904863342, 1910027950,
            1915206561, 1920399213, 1925605944, 1930826791, 1936061793, 1941310990, 1946574418, 1951852116,
            1957144124, 1962450480, 1967771223, 1973106392, 1978456026, 1983820165, 1989198847, 1994592112,
            2000000000,
        };
    }
}
