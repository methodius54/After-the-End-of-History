using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// The labour market, monthly per state (Phase 1 spec 8.1–8.3, plan step 3.4a). Labour
    /// markets are per state and job occupation; establishments' vacancies (target − staff,
    /// targets set weekly by <see cref="Staffing"/>) are matched to the state's applicants.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Spells first.</b> Unemployed people who have been out of work 12 months or more leave
    /// the labour force at 2% a month (spec 8.2): the share past 12 months is read from each
    /// pop's average spell d as e^(−12/d), the share of an exponential spell distribution with
    /// mean d. Then every spell is a month longer.
    /// </para>
    /// <para>
    /// <b>Matching</b>, job occupations in descending order of the state's wage, so each
    /// applicant's best opening comes first: hires = min(V, A, ⌊0.6 √(A V)⌋) (spec 8.3), A the
    /// applicants. Own-occupation applicants go first: the occupation's unemployed, and its
    /// underemployed, who leave their fallback job for it (a vacancy there). Then qualified
    /// unemployed people of other occupations, pro rata by applicants in index order: those
    /// whose own occupation pays no more than the job here, and those for whom it is their
    /// occupation's fallback (<c>Occupations.Fallback</c>). Qualified means education at the
    /// job's minimum or above (spec 8.1), from the pop's education shares; where a share of the
    /// jobs needs advanced education (technologists' 30%), hires are at most the advanced
    /// applicants ÷ that share.
    /// </para>
    /// <para>
    /// <b>Where the hired go</b> (decided with the user 2026-12-17). A hire into a job paying
    /// at least the person's own occupation changes their occupation: they move, with their
    /// share of the pop's deposits and income and their education, into the pop of that
    /// occupation in the same identity group (D1). A hire into their occupation's fallback job,
    /// paying less, keeps them in their pop as underemployed (<c>Pops.Underemployed</c>), paid
    /// the fallback job's wage. Hires are shared among the state's establishments by vacancy.
    /// </para>
    /// <para>
    /// Military (defence budget) and capitalists (owners) are outside the labour market. The
    /// spec's lower matching rate for education-job mismatch has no number:
    /// STOPGAP(SG-026) m is 0.6 throughout. No allocation: per-state totals on the stack.
    /// </para>
    /// </remarks>
    public static class Labour
    {
        /// <summary>The matching efficiency m (spec 8.3).</summary>
        public static readonly Fixed MatchingEfficiency = Fixed.FromRatio(6, 10);
        /// <summary>Months unemployed after which people start leaving the labour force (spec 8.2).</summary>
        public const int LongSpellMonths = 12;
        /// <summary>Share of the long-term unemployed who stop seeking work each month (spec 8.2).</summary>
        public static readonly Fixed DiscouragedShare = Fixed.FromRatio(2, 100);

        private const int O = DataCounts.Occupations;
        private const int Levels = DataCounts.EducationLevels;

        /// <summary>Whether an occupation is in the labour market: not military (defence budget) or capitalists (owners).</summary>
        public static bool InLabourMarket(int occupation) =>
            occupation != (int)Occupation.Military && occupation != (int)Occupation.Capitalists;

        /// <summary>People of working age: size × working share, truncated.</summary>
        public static long WorkingAge(PopStore pops, int i) =>
            (Fixed.FromInt(pops.Size[i]) * pops.WorkingShare[i]).ToLongTruncated();

        /// <summary>
        /// The labour force the pop's status shares give: working age × (1 − not seeking),
        /// truncated. Used to set up the test world; afterwards the labour force is employed +
        /// unemployed.
        /// </summary>
        public static long LabourForceFromShares(PopStore pops, int i)
        {
            Fixed notSeeking = pops.EmploymentStatusShare[i * DataCounts.EmploymentStatuses + (int)EmploymentStatus.NotSeeking];
            return (Fixed.FromInt(pops.Size[i]) * pops.WorkingShare[i] * (Fixed.One - notSeeking)).ToLongTruncated();
        }

        /// <summary>People of pop <paramref name="i"/> holding jobs of occupation <paramref name="job"/>.</summary>
        public static int JobHolders(StaticData data, PopStore pops, int i, int job)
        {
            int o = pops.Occupation[i];
            if (o == job)
                return pops.Employed[i] - pops.Underemployed[i];
            return data.Occupations.Fallback[o] == job ? pops.Underemployed[i] : 0;
        }

        /// <summary>
        /// The pop's kinds of work, as two shares of its working statuses (not seeking left out):
        /// <paramref name="payrollTaxed"/>, the share whose wages carry payroll tax (formal), and
        /// <paramref name="taxCompliance"/>, the income-tax compliance averaged over them (spec
        /// 13.1, from <c>employment_statuses.csv</c>). A pop with nobody in work counts as formal.
        /// Shares and compliance are at most 1, so the sums are done on raw values in integers
        /// (Incomes reads this for every employed pop every day).
        /// </summary>
        public static void WorkShares(StaticData data, PopStore pops, int i, out Fixed payrollTaxed, out Fixed taxCompliance)
        {
            const int S = DataCounts.EmploymentStatuses;
            var statuses = data.Statuses;
            long working = 0, taxed = 0, compliance = 0;
            int row = i * S;
            for (int k = 0; k < S; k++)
            {
                if (k == (int)EmploymentStatus.NotSeeking)
                    continue;
                long share = pops.EmploymentStatusShare[row + k].Raw;
                working += share;
                if (statuses.PayrollTaxed[k] != 0)
                    taxed += share;
                compliance += share * statuses.IncomeTaxCompliance[k].Raw;
            }
            if (working == 0)
            {
                payrollTaxed = Fixed.FromInt(statuses.PayrollTaxed[(int)EmploymentStatus.Formal]);
                taxCompliance = statuses.IncomeTaxCompliance[(int)EmploymentStatus.Formal];
                return;
            }
            payrollTaxed = Fixed.FromRaw(taxed * Fixed.Scale / working);
            taxCompliance = Fixed.FromRaw(compliance / working);
        }

        /// <summary>
        /// Share of a pop's unemployed out of work for less than <paramref name="limitMonths"/>,
        /// from their average spell: 1 − e^(−limit ÷ average), as for an exponential spell
        /// distribution (the same reading as the 12-month rule). 0 for no limit months; 1 while
        /// the average spell is under a tenth of a month. The exponential is read from
        /// <c>StaticData.ExpNegative</c>'s table.
        /// </summary>
        public static Fixed ShareWithin(StaticData data, Fixed averageMonths, int limitMonths)
        {
            if (limitMonths <= 0)
                return Fixed.Zero;
            if (averageMonths < Fixed.FromRatio(1, 10))
                return Fixed.One;
            return Fixed.One - data.ExpNegative.Of(Fixed.FromInt(limitMonths) / averageMonths);
        }


        /// <summary>Share of pop <paramref name="i"/> with at least <paramref name="level"/> education.</summary>
        public static Fixed ShareAtLeast(PopStore pops, int i, int level)
        {
            Fixed share = Fixed.Zero;
            for (int l = level; l < Levels; l++)
                share += pops.EducationShare[i * Levels + l];
            return share;
        }

        public static void MonthlyState(SimState state, int stateId)
        {
            var pops = state.Pops;
            int start = state.States.PopStart[stateId];
            int end = start + state.States.PopCount[stateId];

            for (int i = start; i < end; i++)
                AgeSpells(state.Data, pops, i);

            // Job occupations by descending wage here (insertion sort; ties by occupation id).
            System.Span<int> order = stackalloc int[O];
            int count = 0;
            for (int o = 0; o < O; o++)
            {
                if (!InLabourMarket(o))
                    continue;
                Fixed wage = state.States.Wage[stateId * O + o];
                int k = count++;
                while (k > 0 && state.States.Wage[stateId * O + order[k - 1]] < wage)
                {
                    order[k] = order[k - 1];
                    k--;
                }
                order[k] = o;
            }
            for (int k = 0; k < count; k++)
                Match(state, stateId, order[k]);
        }

        /// <summary>Discouraged workers leave the labour force, then every spell is a month longer.</summary>
        private static void AgeSpells(StaticData data, PopStore pops, int i)
        {
            int unemployed = pops.Unemployed[i];
            if (unemployed == 0)
            {
                pops.MonthsUnemployed[i] = Fixed.Zero;
                return;
            }
            Fixed months = pops.MonthsUnemployed[i];
            if (months >= Fixed.One)
            {
                Fixed longShare = data.ExpNegative.Of(Fixed.FromInt(LongSpellMonths) / months);
                int leaving = (int)(Fixed.FromInt(unemployed) * DiscouragedShare * longShare).ToLongTruncated();
                if (leaving > 0)
                {
                    pops.Unemployed[i] = unemployed - leaving;
                    SyncNotSeeking(pops, i);
                }
            }
            pops.MonthsUnemployed[i] = months + Fixed.One;
        }

        /// <summary>Fills the vacancies of one job occupation in one state.</summary>
        private static void Match(SimState state, int stateId, int job)
        {
            var data = state.Data;
            var pops = state.Pops;
            var est = state.Establishments;
            int buildings = data.Buildings.Count;
            int firstE = stateId * buildings;
            int start = state.States.PopStart[stateId];
            int end = start + state.States.PopCount[stateId];
            Fixed jobWage = state.States.Wage[stateId * O + job];
            int minLevel = data.Occupations.MinEducation[job];
            Fixed advancedShare = data.Occupations.AdvancedJobShare[job];

            long vacancies = 0;
            for (int e = firstE; e < firstE + buildings; e++)
            {
                int k = e * O + job;
                if (est.StaffTarget[k] > est.Staff[k])
                    vacancies += est.StaffTarget[k] - est.Staff[k];
            }
            if (vacancies == 0)
                return;

            // Applicants: own occupation (unemployed and underemployed), then qualified others.
            long own = 0, cross = 0;
            Fixed advanced = Fixed.Zero;
            for (int i = start; i < end; i++)
            {
                int o = pops.Occupation[i];
                if (o == job)
                {
                    own += pops.Unemployed[i] + pops.Underemployed[i];
                    advanced += Fixed.FromInt(pops.Unemployed[i] + pops.Underemployed[i]) * pops.EducationShare[i * Levels + (int)EducationLevel.Advanced];
                }
                else if (IsCrossApplicant(state, stateId, o, job, jobWage))
                {
                    int qualified = Qualified(pops, i, minLevel);
                    cross += qualified;
                    advanced += Fixed.FromInt(pops.Unemployed[i]) * pops.EducationShare[i * Levels + (int)EducationLevel.Advanced];
                }
            }
            long applicants = own + cross;
            if (applicants == 0)
                return;

            long hires = System.Math.Min(vacancies, applicants);
            hires = System.Math.Min(hires, (MatchingEfficiency * Fixed.FromInt(ISqrt(applicants * vacancies))).ToLongTruncated());
            if (advancedShare > Fixed.Zero)
                hires = System.Math.Min(hires, (advanced / advancedShare).ToLongTruncated());
            if (hires <= 0)
                return;

            long ownHires = System.Math.Min(hires, own);
            long crossHires = hires - ownHires;
            long released = 0; // underemployed leaving their fallback job for their own

            // Own occupation, pro rata by applicants, cumulative so the total is exact.
            if (ownHires > 0)
            {
                long soFar = 0, given = 0;
                for (int i = start; i < end; i++)
                {
                    if (pops.Occupation[i] != job)
                        continue;
                    long mine = pops.Unemployed[i] + pops.Underemployed[i];
                    if (mine == 0)
                        continue;
                    soFar += mine;
                    long upTo = ownHires * soFar / own;
                    int x = (int)(upTo - given);
                    given = upTo;
                    if (x == 0)
                        continue;
                    int fromUnemployed = (int)((long)x * pops.Unemployed[i] / mine);
                    int fromUnder = x - fromUnemployed;
                    pops.Unemployed[i] -= fromUnemployed;
                    pops.Employed[i] += fromUnemployed;
                    pops.Underemployed[i] -= fromUnder;
                    released += fromUnder;
                }
            }

            // Others, pro rata by qualified applicants.
            if (crossHires > 0)
            {
                long soFar = 0, given = 0;
                for (int i = start; i < end; i++)
                {
                    int o = pops.Occupation[i];
                    if (o == job || !IsCrossApplicant(state, stateId, o, job, jobWage))
                        continue;
                    int qualified = Qualified(pops, i, minLevel);
                    if (qualified == 0)
                        continue;
                    soFar += qualified;
                    long upTo = crossHires * soFar / cross;
                    int x = (int)(upTo - given);
                    given = upTo;
                    if (x == 0)
                        continue;
                    if (state.States.Wage[stateId * O + o] > jobWage)
                    {
                        // Its fallback, paying less: underemployed, staying in the pop.
                        pops.Unemployed[i] -= x;
                        pops.Employed[i] += x;
                        pops.Underemployed[i] += x;
                    }
                    else
                    {
                        // A job paying at least as much: they change occupation.
                        int target = i - o + job; // same identity group (D1: occupation order)
                        pops.Unemployed[i] -= x;
                        MovePeople(pops, i, target, x, minLevel);
                        pops.Employed[target] += x;
                        SyncNotSeeking(pops, target);
                    }
                }
            }

            // The hires join the establishments, by vacancy.
            {
                long soFar = 0, given = 0;
                for (int e = firstE; e < firstE + buildings; e++)
                {
                    int k = e * O + job;
                    int open = est.StaffTarget[k] - est.Staff[k];
                    if (open <= 0)
                        continue;
                    soFar += open;
                    long upTo = hires * soFar / vacancies;
                    est.Staff[k] += (int)(upTo - given);
                    given = upTo;
                }
            }

            if (released > 0)
            {
                int fallback = data.Occupations.Fallback[job];
                RemoveStaff(state, stateId, fallback, released);
            }
        }

        private static bool IsCrossApplicant(SimState state, int stateId, int occupation, int job, Fixed jobWage) =>
            InLabourMarket(occupation)
            && (state.Data.Occupations.Fallback[occupation] == job || state.States.Wage[stateId * O + occupation] <= jobWage);

        /// <summary>Pop <paramref name="i"/>'s unemployed with at least <paramref name="level"/> education.</summary>
        private static int Qualified(PopStore pops, int i, int level) =>
            (int)(Fixed.FromInt(pops.Unemployed[i]) * ShareAtLeast(pops, i, level)).ToLongTruncated();

        /// <summary>
        /// Takes <paramref name="people"/> staff of one job occupation out of a state's
        /// establishments, by staff (cumulative), without touching the pops: the caller has
        /// already accounted for where those people went.
        /// </summary>
        private static void RemoveStaff(SimState state, int stateId, int job, long people)
        {
            var est = state.Establishments;
            int buildings = state.Data.Buildings.Count;
            int firstE = stateId * buildings;
            long total = 0;
            for (int e = firstE; e < firstE + buildings; e++)
                total += est.Staff[e * O + job];
            long soFar = 0, given = 0;
            for (int e = firstE; e < firstE + buildings; e++)
            {
                int k = e * O + job;
                if (est.Staff[k] == 0)
                    continue;
                soFar += est.Staff[k];
                long upTo = people * soFar / total;
                est.Staff[k] -= (int)(upTo - given);
                given = upTo;
            }
        }

        /// <summary>
        /// People of one job occupation in one state lose their jobs (staff already taken out of
        /// the establishments): shared among the pops holding those jobs by headcount, each
        /// becoming unemployed in its own pop. New spells start at 0 months.
        /// </summary>
        public static void LoseJobs(SimState state, int stateId, int job, long people)
        {
            var data = state.Data;
            var pops = state.Pops;
            int start = state.States.PopStart[stateId];
            int end = start + state.States.PopCount[stateId];
            long holders = 0;
            for (int i = start; i < end; i++)
                holders += JobHolders(data, pops, i, job);
            if (holders == 0)
                return;
            long soFar = 0, given = 0;
            for (int i = start; i < end; i++)
            {
                int mine = JobHolders(data, pops, i, job);
                if (mine == 0)
                    continue;
                soFar += mine;
                long upTo = people * soFar / holders;
                int x = (int)(upTo - given);
                given = upTo;
                if (x == 0)
                    continue;
                if (pops.Occupation[i] != job)
                    pops.Underemployed[i] -= x;
                pops.Employed[i] -= x;
                int before = pops.Unemployed[i];
                pops.Unemployed[i] = before + x;
                pops.MonthsUnemployed[i] = Fixed.MulDiv(pops.MonthsUnemployed[i], Fixed.FromInt(before), Fixed.FromInt(before + x));
            }
        }

        /// <summary>
        /// Moves <paramref name="people"/> working-age people from pop <paramref name="from"/> to
        /// pop <paramref name="to"/> (D1: a change of occupation is a move between pops), with
        /// their share of its deposits and income, and education at <paramref name="minLevel"/>
        /// or above in the pop's proportions. Working and retired shares follow the counts. The
        /// caller sets employment in both pops; status shares are brought into line here.
        /// </summary>
        public static void MovePeople(PopStore pops, int from, int to, int people, int minLevel)
        {
            int sizeFrom = pops.Size[from], sizeTo = pops.Size[to];
            long workingFrom = WorkingAge(pops, from), workingTo = WorkingAge(pops, to);
            long retiredFrom = (Fixed.FromInt(sizeFrom) * pops.RetiredShare[from]).ToLongTruncated();
            long retiredTo = (Fixed.FromInt(sizeTo) * pops.RetiredShare[to]).ToLongTruncated();

            Fixed deposits = Fixed.MulDiv(pops.Deposits[from], Fixed.FromInt(people), Fixed.FromInt(sizeFrom));
            pops.Deposits[from] -= deposits;
            pops.Deposits[to] += deposits;
            Fixed income = Fixed.MulDiv(pops.Income[from], Fixed.FromInt(people), Fixed.FromInt(sizeFrom));
            pops.Income[from] -= income;
            pops.Income[to] += income;
            // Their share of what the pop put in the purse this month, so the refund follows them (3.3a).
            Fixed contribution = Fixed.MulDiv(pops.Contribution[from], Fixed.FromInt(people), Fixed.FromInt(sizeFrom));
            pops.Contribution[from] -= contribution;
            pops.Contribution[to] += contribution;
            // Their share of the pop's durables (3.3b).
            for (int d = 0; d < DataCounts.Durables; d++)
            {
                int kFrom = from * DataCounts.Durables + d, kTo = to * DataCounts.Durables + d;
                Fixed stock = Fixed.MulDiv(pops.DurableStocks[kFrom], Fixed.FromInt(people), Fixed.FromInt(sizeFrom));
                pops.DurableStocks[kFrom] -= stock;
                pops.DurableStocks[kTo] += stock;
            }

            // Education: the movers have the pop's shares from minLevel up, rescaled.
            Fixed qualified = ShareAtLeast(pops, from, minLevel);
            System.Span<Fixed> mover = stackalloc Fixed[Levels];
            for (int l = 0; l < Levels; l++)
                mover[l] = l < minLevel || qualified == Fixed.Zero ? Fixed.Zero : pops.EducationShare[from * Levels + l] / qualified;
            if (qualified == Fixed.Zero)
                mover[minLevel] = Fixed.One;
            int newFrom = sizeFrom - people, newTo = sizeTo + people;
            for (int l = 0; l < Levels; l++)
            {
                Fixed moved = mover[l] * people;
                if (newFrom > 0)
                    pops.EducationShare[from * Levels + l] = Fixed.Max(Fixed.Zero, (pops.EducationShare[from * Levels + l] * sizeFrom - moved) / newFrom);
                pops.EducationShare[to * Levels + l] = (pops.EducationShare[to * Levels + l] * sizeTo + moved) / newTo;
            }
            if (newFrom > 0)
                Normalise(pops.EducationShare, from * Levels, Levels);
            Normalise(pops.EducationShare, to * Levels, Levels);

            pops.Size[from] = newFrom;
            pops.Size[to] = newTo;
            if (newFrom > 0)
            {
                pops.WorkingShare[from] = Fixed.FromRatio(workingFrom - people, newFrom);
                pops.RetiredShare[from] = Fixed.FromRatio(retiredFrom, newFrom);
                SyncNotSeeking(pops, from);
            }
            pops.WorkingShare[to] = Fixed.FromRatio(workingTo + people, newTo);
            pops.RetiredShare[to] = Fixed.FromRatio(retiredTo, newTo);
            if (sizeTo == 0)
            {
                // An empty pop takes the movers' kinds of work from the pop they left.
                for (int k = 0; k < DataCounts.EmploymentStatuses; k++)
                    pops.EmploymentStatusShare[to * DataCounts.EmploymentStatuses + k] =
                        pops.EmploymentStatusShare[from * DataCounts.EmploymentStatuses + k];
            }
        }

        /// <summary>
        /// Sets the not-seeking share to the working-age people outside the labour force
        /// (employed + unemployed), scaling the other statuses to fill the rest.
        /// </summary>
        public static void SyncNotSeeking(PopStore pops, int i)
        {
            long working = WorkingAge(pops, i);
            if (working <= 0)
                return;
            long labour = pops.Employed[i] + pops.Unemployed[i];
            Fixed notSeeking = labour >= working ? Fixed.Zero : Fixed.One - Fixed.FromRatio(labour, working);
            SetNotSeeking(pops, i, notSeeking);
        }

        private static void SetNotSeeking(PopStore pops, int i, Fixed notSeeking)
        {
            const int S = DataCounts.EmploymentStatuses;
            int ns = (int)EmploymentStatus.NotSeeking;
            Fixed others = Fixed.One - pops.EmploymentStatusShare[i * S + ns];
            Fixed room = Fixed.One - notSeeking;
            Fixed placed = Fixed.Zero;
            for (int k = 1; k < S; k++)
            {
                if (k == ns)
                    continue;
                Fixed share = others == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(pops.EmploymentStatusShare[i * S + k], room, others);
                pops.EmploymentStatusShare[i * S + k] = share;
                placed += share;
            }
            pops.EmploymentStatusShare[i * S + ns] = notSeeking;
            pops.EmploymentStatusShare[i * S + (int)EmploymentStatus.Formal] = room - placed; // formal takes the rounding
        }

        /// <summary>Makes shares sum to exactly 1, the largest absorbing the rounding.</summary>
        private static void Normalise(Fixed[] shares, int offset, int count)
        {
            Fixed sum = Fixed.Zero;
            int largest = offset;
            for (int k = offset; k < offset + count; k++)
            {
                sum += shares[k];
                if (shares[k] > shares[largest])
                    largest = k;
            }
            shares[largest] += Fixed.One - sum;
        }

        /// <summary>Integer square root, rounded down.</summary>
        public static long ISqrt(long n)
        {
            if (n <= 0)
                return 0;
            // Newton's method from an over-estimate (a power of two above √n): it falls
            // monotonically to ⌊√n⌋. Integer only (no floating point in the sim).
            int bits = 64 - LeadingZeros((ulong)n);
            long x = 1L << ((bits + 1) / 2);
            while (true)
            {
                long next = (x + n / x) / 2;
                if (next >= x)
                    return x;
                x = next;
            }
        }

        private static int LeadingZeros(ulong v)
        {
            int n = 0;
            for (ulong bit = 1UL << 63; bit != 0 && (v & bit) == 0; bit >>= 1)
                n++;
            return n;
        }
    }
}
