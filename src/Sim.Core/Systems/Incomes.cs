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
    /// day's receipts (after income tax, withheld at source) as a yearly rate, smoothed over a month. Military pops
    /// are paid from the defence budget (M6), so they get nothing from work yet.
    /// </para>
    /// <para>
    /// The state's part (plan step 3.2, spec 13.1 and 8.5): payroll tax comes off each state's wage
    /// bill before it is shared out (the wage bill is compensation of employees, so the
    /// contributions of employer and employee both fall inside it); income tax is withheld from
    /// each pop's wages at the average of SPEC-030's marginal rates for its wage income per head
    /// of the whole pop. Unemployed people (<c>Pops.Unemployed</c>) still within the nation's
    /// benefit duration (<c>Nations.BenefitMonths</c>; the share read from the pop's average
    /// spell, <see cref="Labour.ShareWithin"/>) draw the benefit, replacement × the state's
    /// occupation wage, and every retired person the pay-as-you-go pension, replacement × the
    /// occupation wage (capitalists have no wage, so no pension). The flows are recorded by
    /// nation in scratch, and <c>Systems.NationBudgets</c> books them.
    /// </para>
    /// <para>
    /// Employment status (step 3.4a, spec 13.1): payroll tax falls on formal wages only, the
    /// formal share of each job pool's holders by their pops' status shares; income tax due is
    /// scaled by the pops' compliance by status (<c>employment_statuses.csv</c>: formal 100%,
    /// self-employed 70%, gig 30%, informal 0%). Underemployed people are paid from their
    /// fallback job's wage bill. STOPGAP(SG-030): collection efficiency is 1 until M6.
    /// </para>
    /// <para>No allocation: per-state running totals live on the stack.</para>
    /// </summary>
    public static class Incomes
    {
        /// <summary>Share of a day's profit paid out (D5).</summary>
        public static readonly Fixed PayoutShare = Fixed.FromRatio(1, 2);
        /// <summary>Days over which <c>Pops.Income</c> follows its receipts.</summary>
        private const int IncomeSmoothingDays = SimCalendar.TicksPerMonth;

        // SPEC-030: marginal rates by 7.2's bands of income per head (money units, $1,000).
        private static readonly Fixed BandOne = Fixed.FromInt(10), BandTwo = Fixed.FromInt(30), BandThree = Fixed.FromInt(80);
        private static readonly Fixed RateOne = Fixed.FromRatio(4, 10), RateTwo = Fixed.FromRatio(7, 10);

        /// <summary>
        /// A year's income tax per head on <paramref name="incomePerHead"/> a year (SPEC-030):
        /// nothing under $10k, 0.4 × the top rate from $10k to $30k, 0.7 × from $30k to $80k, the
        /// top rate above.
        /// </summary>
        public static Fixed IncomeTaxPerHead(Fixed topRate, Fixed incomePerHead)
        {
            Fixed tax = Fixed.Zero;
            if (incomePerHead > BandOne)
                tax += RateOne * (Fixed.Min(incomePerHead, BandTwo) - BandOne);
            if (incomePerHead > BandTwo)
                tax += RateTwo * (Fixed.Min(incomePerHead, BandThree) - BandTwo);
            if (incomePerHead > BandThree)
                tax += incomePerHead - BandThree;
            return tax * topRate;
        }

        /// <summary>Occupations establishments hire, so the ones that can be unemployed.</summary>
        private static bool Hired(int o) => o != (int)Occupation.Military && o != (int)Occupation.Capitalists;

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
            System.Array.Clear(scratch.PayrollTaxPaid, 0, nations);
            System.Array.Clear(scratch.IncomeTaxPaid, 0, nations);
            System.Array.Clear(scratch.BenefitsPaid, 0, nations);
            System.Array.Clear(scratch.PensionsPaid, 0, nations);
            var nationStore = state.Nations;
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

            // Wages per head for each job occupation; the last pop holding such jobs also gets the
            // rounding remainder, so the pops receive exactly what was paid.
            System.Span<long> employed = stackalloc long[DataCounts.Occupations];
            System.Span<int> last = stackalloc int[DataCounts.Occupations];
            System.Span<Fixed> perHead = stackalloc Fixed[DataCounts.Occupations];
            System.Span<Fixed> remainder = stackalloc Fixed[DataCounts.Occupations];
            System.Span<Fixed> formalHeads = stackalloc Fixed[DataCounts.Occupations];
            System.Span<Fixed> benefitPerPerson = stackalloc Fixed[DataCounts.Occupations];
            System.Span<Fixed> pensionPerPerson = stackalloc Fixed[DataCounts.Occupations];
            int[] fallback = state.Data.Occupations.Fallback;
            // Each pop's tax compliance, kept from the heads pass for the pay pass (status shares by pop).
            int maxPops = 0;
            for (int s = 0; s < state.States.Count; s++)
                maxPops = System.Math.Max(maxPops, state.States.PopCount[s]);
            System.Span<Fixed> compliance = stackalloc Fixed[maxPops];
            for (int s = 0; s < state.States.Count; s++)
            {
                int start = state.States.PopStart[s], end = start + state.States.PopCount[s];
                int nation = state.States.Owner[s];
                employed.Clear();
                formalHeads.Clear();
                last.Fill(-1);
                // Heads in each job occupation: a pop's own-occupation jobs, and its
                // underemployed in its fallback job (step 3.4a); and how many of them work
                // formally, by the pop's status shares, for payroll tax (spec 13.1: formal wages).
                for (int i = start; i < end; i++)
                {
                    int o = pops.Occupation[i];
                    int own = pops.Employed[i] - pops.Underemployed[i];
                    int under = pops.Underemployed[i];
                    if (own <= 0 && under <= 0)
                        continue;
                    Labour.WorkShares(state.Data, pops, i, out Fixed payrollShare, out compliance[i - start]);
                    if (own > 0)
                    {
                        employed[o] += own;
                        formalHeads[o] += payrollShare * own;
                        last[o] = i;
                    }
                    if (under > 0)
                    {
                        int f = fallback[o];
                        employed[f] += under;
                        formalHeads[f] += payrollShare * under;
                        last[f] = i;
                    }
                }
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    Fixed gross = scratch.WagesPaid[s * DataCounts.Occupations + o];
                    Fixed payroll = employed[o] == 0 ? Fixed.Zero
                        : Fixed.MulDiv(gross * nationStore.PayrollTaxRate[nation], formalHeads[o], Fixed.FromInt(employed[o]));
                    scratch.PayrollTaxPaid[nation] += payroll;
                    Fixed bill = gross - payroll;
                    // A year's benefit and pension per person, from the state's occupation wage
                    // (divided into days only after multiplying by people, so nothing rounds away).
                    Fixed occupationWage = state.States.Wage[s * DataCounts.Occupations + o];
                    benefitPerPerson[o] = Hired(o) ? occupationWage * nationStore.BenefitReplacement[nation] : Fixed.Zero;
                    pensionPerPerson[o] = o != (int)Occupation.Capitalists ? occupationWage * nationStore.PensionReplacement[nation] : Fixed.Zero;
                    perHead[o] = employed[o] == 0 ? Fixed.Zero : Fixed.FromRaw(bill.Raw / employed[o]);
                    remainder[o] = employed[o] == 0 ? Fixed.Zero : Fixed.FromRaw(bill.Raw - checked(perHead[o].Raw * employed[o]));
                }

                for (int i = start; i < end; i++)
                {
                    int o = pops.Occupation[i];
                    int under = pops.Underemployed[i];
                    Fixed wage = Fixed.FromRaw(checked(perHead[o].Raw * (pops.Employed[i] - under)));
                    if (i == last[o])
                        wage += remainder[o];
                    if (under > 0)
                    {
                        int f = fallback[o];
                        wage += Fixed.FromRaw(checked(perHead[f].Raw * under));
                        if (i == last[f])
                            wage += remainder[f];
                    }
                    int size = pops.Size[i];
                    Fixed received = wage, tax = Fixed.Zero;
                    if (wage > Fixed.Zero)
                    {
                        // Tax due at SPEC-030's rates, times the compliance of the pop's kinds of work.
                        Fixed perHeadYear = wage * SimCalendar.TicksPerYear / size;
                        Fixed due = Fixed.FromRaw(checked(IncomeTaxPerHead(nationStore.IncomeTaxTopRate[nation], perHeadYear).Raw * size) / SimCalendar.TicksPerYear);
                        tax = Fixed.Min(wage, due * compliance[i - start]);
                        scratch.IncomeTaxPaid[nation] += tax;
                        received -= tax;
                    }
                    if (benefitPerPerson[o] != Fixed.Zero && pops.Unemployed[i] > 0)
                    {
                        // The unemployed still within the benefit's duration (spec 8.5).
                        Fixed eligible = Fixed.FromInt(pops.Unemployed[i])
                            * Labour.ShareWithin(state.Data, pops.MonthsUnemployed[i], nationStore.BenefitMonths[nation]);
                        Fixed benefit = Fixed.FromRaw(checked(benefitPerPerson[o].Raw * eligible.Raw) / (Fixed.Scale * SimCalendar.TicksPerYear));
                        scratch.BenefitsPaid[nation] += benefit;
                        received += benefit;
                    }
                    if (pensionPerPerson[o] != Fixed.Zero && size > 0)
                    {
                        Fixed pension = Fixed.FromRaw(checked(pensionPerPerson[o].Raw * size * pops.RetiredShare[i].Raw) / (Fixed.Scale * SimCalendar.TicksPerYear));
                        scratch.PensionsPaid[nation] += pension;
                        received += pension;
                    }
                    if (o == (int)Occupation.Capitalists && pops.Size[i] > 0 && scratch.Payout[nation] > Fixed.Zero)
                    {
                        scratch.CapitalistsSoFar[nation] += Fixed.FromInt(pops.Size[i]);
                        Fixed upTo = Fixed.MulDiv(scratch.Payout[nation], scratch.CapitalistsSoFar[nation], scratch.Capitalists[nation]);
                        received += upTo - scratch.PayoutSoFar[nation];
                        scratch.PayoutSoFar[nation] = upTo;
                    }
                    pops.Deposits[i] += received;
                    // Income is after income tax, which is withheld here: what the pop budgets with (3.3a).
                    pops.Income[i] = Fixed.FromRaw(pops.Income[i].Raw + (checked(received.Raw * SimCalendar.TicksPerYear) - pops.Income[i].Raw) / IncomeSmoothingDays);
                }
            }
        }
    }
}
