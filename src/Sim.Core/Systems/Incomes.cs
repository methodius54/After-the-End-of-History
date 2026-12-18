using Sim.Core.Data;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Pays pops their income, daily after production, markets and services (plan step 3.1, D5).
    /// <para>
    /// Wages: what each state's establishments paid today in an occupation
    /// (<c>Scratch.WagesPaid</c>, from Production) goes to that state's pops of the occupation in
    /// proportion to how many of them are employed (<c>Pops.Employed</c>, from Staffing).
    /// </para>
    /// <para>
    /// Profit: each corporation pays out half of its day's profit, when positive (D5's 50%, the
    /// spec's default payout), to its home nation's capitalist pops in proportion to their size.
    /// A day's profit is the change in the corporation's cash since Production started today, so
    /// it counts sales, input purchases, wages, services and subsidies. Paid daily so no
    /// month's profit needs keeping; a loss-making day pays nothing and isn't carried forward.
    /// </para>
    /// <para>
    /// Every payment is shared out cumulatively, so the pops receive exactly what was paid. Money
    /// goes into <c>Pops.Deposits</c> (plain cash until banks, M4); <c>Pops.Income</c> follows the
    /// day's receipts as a yearly rate, smoothed over a month. Military pops are paid from the
    /// defence budget (M6) and retirees from pensions (3.2), so neither gets anything yet.
    /// </para>
    /// <para>No allocation: per-state running totals live on the stack.</para>
    /// </summary>
    public static class Incomes
    {
        /// <summary>Share of a day's profit paid out (D5).</summary>
        public static readonly Fixed PayoutShare = Fixed.FromRatio(1, 2);
        /// <summary>Days over which <c>Pops.Income</c> follows its receipts.</summary>
        private const int IncomeSmoothingDays = SimCalendar.TicksPerMonth;

        public static void Daily(SimState state)
        {
            var pops = state.Pops;
            var scratch = state.Scratch;
            var corporations = state.Corporations;
            int nations = state.NationCount;

            // Payouts by nation, and the capitalists who receive them.
            System.Array.Clear(scratch.Payout, 0, nations);
            System.Array.Clear(scratch.Capitalists, 0, nations);
            System.Array.Clear(scratch.CapitalistsSoFar, 0, nations);
            System.Array.Clear(scratch.PayoutSoFar, 0, nations);
            for (int s = 0; s < state.States.Count; s++)
            {
                long people = 0;
                int end = state.States.PopStart[s] + state.States.PopCount[s];
                // Each identity group's capitalists are its last pop (occupation order, D1).
                for (int i = state.States.PopStart[s] + (int)Occupation.Capitalists; i < end; i += DataCounts.Occupations)
                    people += pops.Size[i];
                scratch.Capitalists[state.States.Owner[s]] += Fixed.FromInt(people);
            }
            for (int c = 0; c < corporations.Count; c++)
            {
                Fixed profit = corporations.Cash[c] - scratch.CashAtDayStart[c];
                int home = corporations.HomeNation[c];
                if (profit <= Fixed.Zero || scratch.Capitalists[home] == Fixed.Zero)
                    continue; // no capitalists to pay: the corporation keeps it
                Fixed paid = profit * PayoutShare;
                corporations.Cash[c] -= paid;
                scratch.Payout[home] += paid;
            }

            // Wages per head for each occupation; the last employed pop also gets the rounding
            // remainder, so the pops receive exactly what was paid.
            System.Span<long> employed = stackalloc long[DataCounts.Occupations];
            System.Span<int> last = stackalloc int[DataCounts.Occupations];
            System.Span<Fixed> perHead = stackalloc Fixed[DataCounts.Occupations];
            System.Span<Fixed> remainder = stackalloc Fixed[DataCounts.Occupations];
            for (int s = 0; s < state.States.Count; s++)
            {
                int start = state.States.PopStart[s], end = start + state.States.PopCount[s];
                int nation = state.States.Owner[s];
                employed.Clear();
                last.Fill(-1);
                for (int i = start; i < end; i++)
                {
                    int n = pops.Employed[i];
                    if (n > 0)
                    {
                        employed[pops.Occupation[i]] += n;
                        last[pops.Occupation[i]] = i;
                    }
                }
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    Fixed bill = scratch.WagesPaid[s * DataCounts.Occupations + o];
                    perHead[o] = employed[o] == 0 ? Fixed.Zero : Fixed.FromRaw(bill.Raw / employed[o]);
                    remainder[o] = employed[o] == 0 ? Fixed.Zero : Fixed.FromRaw(bill.Raw - checked(perHead[o].Raw * employed[o]));
                }

                for (int i = start; i < end; i++)
                {
                    int o = pops.Occupation[i];
                    Fixed received = Fixed.FromRaw(checked(perHead[o].Raw * pops.Employed[i]));
                    if (i == last[o])
                        received += remainder[o];
                    if (o == (int)Occupation.Capitalists && pops.Size[i] > 0 && scratch.Payout[nation] > Fixed.Zero)
                    {
                        scratch.CapitalistsSoFar[nation] += Fixed.FromInt(pops.Size[i]);
                        Fixed upTo = Fixed.MulDiv(scratch.Payout[nation], scratch.CapitalistsSoFar[nation], scratch.Capitalists[nation]);
                        received += upTo - scratch.PayoutSoFar[nation];
                        scratch.PayoutSoFar[nation] = upTo;
                    }
                    pops.Deposits[i] += received;
                    pops.Income[i] += (received * SimCalendar.TicksPerYear - pops.Income[i]) / IncomeSmoothingDays;
                }
            }
        }
    }
}
