using Sim.Core.Data;
using Sim.Core.Systems;

namespace Sim.Core
{
    /// <summary>
    /// STOPGAP(SG-025): sizes the test world so its pops can afford what it makes (plan step 3.0,
    /// option A). Random placement sized by population left the world employing 16% of its
    /// people, and the stand-in buyer (SG-012) hid that no one could buy the output. Here the
    /// world is solved backward from a target: at <see cref="TargetEmployment"/> of each pop's
    /// labour force, pops' income (wages; capitalists, half of their nation's profit) gives their
    /// spending by the household rule (<see cref="Households.Spend"/>, spec 7.2); producers grow
    /// to meet it, regionally for regional goods and per state for housing and local services;
    /// lines nobody's pops buy from (capital goods, military, construction, administration: what
    /// investment, the state and exports will buy, M4, M6 and M8) are scaled so each state's jobs
    /// reach the target; each state's occupations are matched to its jobs; and each nation's wages
    /// are scaled toward a <see cref="TargetLabourShare"/> of value added. A few passes, since
    /// each step moves the others. Targets from the World Bank (employment ~44% of the world's
    /// people) and OECD (compensation ~53% of value added): <c>docs/data-sources/README.md</c>.
    /// </summary>
    public static partial class TestWorldGenerator
    {
        /// <summary>Share of each pop's labour force employed: about 44% of the population.</summary>
        public static readonly Fixed TargetEmployment = Fixed.FromRatio(90, 100);
        /// <summary>Wages as a share of value added at reference prices.</summary>
        public static readonly Fixed TargetLabourShare = Fixed.FromRatio(55, 100);
        /// <summary>Share of profit paid out to the nation's capitalist pops (D5, the spec's default).</summary>
        private static readonly Fixed Payout = Fixed.FromRatio(1, 2);
        private const int CalibrationPasses = 5;
        /// <summary>Bounds on one pass's change to a nation's wages or a state's filler lines.</summary>
        private static readonly Fixed MaxStep = Fixed.FromInt(2);
        private static readonly Fixed MinStep = Fixed.FromRatio(1, 2);

        private static void Calibrate(SimState state)
        {
            var data = state.Data;
            int productCount = data.Products.Count;
            var regional = new Fixed[state.Regions.Count * productCount];
            var local = new Fixed[state.States.Count * productCount];
            var payout = new Fixed[state.NationCount];

            for (int pass = 0; pass < CalibrationPasses; pass++)
            {
                HouseholdDemand(state, payout, regional, local);
                BalanceRegionalSupply(state, regional);
                BalanceLocalSupply(state, local);
                ShrinkRegionalSurplus(state, regional);
                FillToTargetJobs(state);
                MatchOccupations(state);
                for (int s = 0; s < state.States.Count; s++)
                    Staffing.WeeklyState(state, s);
                ScaleWages(state, payout);
            }
            // Wages moved last: size to the demand they give, with wages held, until growing one
            // industry no longer takes workers another needs.
            for (int pass = 0; pass < SettlingPasses; pass++)
            {
                HouseholdDemand(state, payout, regional, local);
                BalanceRegionalSupply(state, regional);
                BalanceLocalSupply(state, local);
                ShrinkRegionalSurplus(state, regional);
                MatchOccupations(state);
                for (int s = 0; s < state.States.Count; s++)
                    Staffing.WeeklyState(state, s);
            }
        }

        private const int SettlingPasses = 3;

        /// <summary>Supply above this multiple of what's wanted is cut back to it (producers of goods pops buy).</summary>
        private static readonly Fixed SurplusLimit = Fixed.FromRatio(110, 100);

        /// <summary>
        /// Cuts each region's producers of goods pops buy back to their establishments' use plus
        /// pops' demand, with <see cref="SupplyHeadroom"/>, where an earlier pass overshot by more
        /// than <see cref="SurplusLimit"/> (growth only ever adds).
        /// </summary>
        private static void ShrinkRegionalSurplus(SimState state, Fixed[] demand)
        {
            var data = state.Data;
            int productCount = data.Products.Count;
            var supply = new Fixed[state.Regions.Count * productCount];
            var use = new Fixed[state.Regions.Count * productCount];
            var flows = new Fixed[productCount];
            RegionalFlows(state, supply, use, flows);
            for (int cell = 0; cell < supply.Length; cell++)
            {
                if (demand[cell] == Fixed.Zero)
                    continue;
                Fixed wanted = (use[cell] + demand[cell]) * SupplyHeadroom;
                if (supply[cell] <= wanted * SurplusLimit)
                    continue;
                int r = cell / productCount, p = cell % productCount;
                Fixed factor = Fixed.Max(MinStep, wanted / supply[cell]);
                for (int s = 0; s < state.States.Count; s++)
                    if (state.States.Region[s] == r)
                        for (int l = 0; l < data.Lines.Count; l++)
                            if (data.Lines.Output[l] == p)
                                ScaleLine(state, s, l, factor);
            }
        }

        /// <summary>Whether an occupation staffs establishments: not military (no building in Phase 1) or capitalists (owners).</summary>
        private static bool Staffs(int occupation) =>
            occupation != (int)Occupation.Military && occupation != (int)Occupation.Capitalists;

        /// <summary>
        /// Pops' spending a day at the target employment and reference prices, region × product
        /// for regional products (<see cref="IsRegionalProduct"/>) and state × product for the
        /// rest. Military pops are paid as if employed (the defence budget, M6).
        /// </summary>
        private static void HouseholdDemand(SimState state, Fixed[] payout, Fixed[] regional, Fixed[] local)
        {
            var data = state.Data;
            var pops = state.Pops;
            int productCount = data.Products.Count;
            System.Array.Clear(regional, 0, regional.Length);
            System.Array.Clear(local, 0, local.Length);

            var capitalists = new long[state.NationCount];
            for (int i = 0; i < pops.Count; i++)
                if (pops.Occupation[i] == (byte)Occupation.Capitalists)
                    capitalists[state.States.Owner[state.Provinces.State[pops.Province[i]]]] += pops.Size[i];

            var prices = new Fixed[productCount];
            for (int p = 0; p < productCount; p++)
                prices[p] = data.Products.ReferencePrice[p];
            var yearly = new Fixed[productCount];
            Fixed days = Fixed.FromInt(SimCalendar.TicksPerYear);

            for (int s = 0; s < state.States.Count; s++)
            {
                System.Array.Clear(yearly, 0, yearly.Length);
                int nation = state.States.Owner[s];
                for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                {
                    int o = pops.Occupation[i];
                    if (pops.Size[i] == 0)
                        continue;
                    Fixed income = o == (int)Occupation.Capitalists
                        ? (capitalists[nation] == 0 ? Fixed.Zero : Fixed.MulDiv(payout[nation], Fixed.FromInt(pops.Size[i]), Fixed.FromInt(capitalists[nation])))
                        : Fixed.FromInt(pops.Size[i]) * pops.WorkingShare[i] * TargetEmployment * state.States.Wage[s * DataCounts.Occupations + o];
                    Households.Spend(data, pops.Size[i], income, Fixed.Zero, data.Occupations.SavingRate[o],
                        data.Occupations.NeedsMultiplier[o], prices, yearly);
                }
                int r = state.States.Region[s];
                for (int p = 0; p < productCount; p++)
                {
                    Fixed daily = yearly[p] / days;
                    if (IsRegionalProduct(data.Products, p))
                        regional[r * productCount + p] += daily;
                    else
                        local[s * productCount + p] += daily;
                }
            }
        }

        /// <summary>
        /// Grows each state's producers of housing and local services until they make what the
        /// state's establishments use plus its pops' demand, with <see cref="SupplyHeadroom"/>; a
        /// state with no producer gets one. Best effort where labour runs short: the occupation
        /// match and the next pass fill it.
        /// </summary>
        private static void BalanceLocalSupply(SimState state, Fixed[] demand)
        {
            var data = state.Data;
            int productCount = data.Products.Count;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            var supply = new Fixed[state.States.Count * productCount];
            var use = new Fixed[state.States.Count * productCount];
            var flows = new Fixed[productCount];
            for (int e = 0; e < state.Establishments.Count; e++)
            {
                Fixed utilisation = Production.Utilisation(state, e);
                if (utilisation < Fixed.Zero)
                    continue;
                System.Array.Clear(flows, 0, flows.Length);
                Production.RunEstablishment(state, e, utilisation, flows);
                int row = e / buildings * productCount;
                for (int p = 0; p < productCount; p++)
                {
                    if (flows[p] > Fixed.Zero)
                        supply[row + p] += flows[p];
                    else
                        use[row + p] -= flows[p];
                }
            }

            for (int s = 0; s < state.States.Count; s++)
            {
                for (int p = 0; p < productCount; p++)
                {
                    int cell = s * productCount + p;
                    if (IsRegionalProduct(data.Products, p))
                        continue;
                    Fixed wanted = (use[cell] + demand[cell]) * SupplyHeadroom;
                    if (wanted == Fixed.Zero || supply[cell] == wanted)
                        continue;
                    if (supply[cell] > wanted)
                    {
                        // Cut back an overshoot from an earlier pass.
                        if (supply[cell] > wanted * SurplusLimit)
                            for (int l = 0; l < lines; l++)
                                if (data.Lines.Output[l] == p)
                                    ScaleLine(state, s, l, Fixed.Max(MinStep, wanted / supply[cell]));
                        continue;
                    }
                    if (supply[cell] == Fixed.Zero)
                    {
                        AddProducer(state, s, p, wanted);
                        continue;
                    }
                    Fixed factor = Fixed.Min(MaxGrowthPerPass * MaxGrowthPerPass, wanted / supply[cell]);
                    for (int l = 0; l < lines; l++)
                        if (data.Lines.Output[l] == p)
                            ScaleLine(state, s, l, factor);
                }
            }
        }

        /// <summary>
        /// Products only investment, the state and exports buy: no pop buys them and no recipe uses
        /// them as an input, so their producers can be sized to fill jobs without starving anyone.
        /// Capital goods, military goods, construction and administration.
        /// </summary>
        private static bool[] FillerProducts(StaticData data)
        {
            var filler = new bool[data.Products.Count];
            for (int p = 0; p < filler.Length; p++)
            {
                var tier = data.Products.Tier[p];
                string id = data.Products.Id[p];
                filler[p] = tier == GoodTier.Military || id == "construction" || id == "administration"
                    || id == "aircraft" || id == "ships" || id == "robots" || id == "vehicles";
            }
            return filler;
        }

        /// <summary>
        /// Scales each state's filler lines (<see cref="FillerProducts"/>) so its jobs approach the
        /// target share of its labour force, by at most <see cref="MaxStep"/> each way a pass.
        /// </summary>
        private static void FillToTargetJobs(SimState state)
        {
            var data = state.Data;
            var est = state.Establishments;
            var pops = state.Pops;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            var filler = FillerProducts(data);
            for (int s = 0; s < state.States.Count; s++)
                Staffing.WeeklyState(state, s);

            for (int s = 0; s < state.States.Count; s++)
            {
                long labour = 0;
                for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                    if (Staffs(pops.Occupation[i]))
                        labour += (Fixed.FromInt(pops.Size[i]) * pops.WorkingShare[i]).ToLongTruncated();
                long target = (Fixed.FromInt(labour) * TargetEmployment).ToLongTruncated();

                long jobs = 0, fillerJobs = 0;
                for (int b = 0; b < buildings; b++)
                {
                    int e = s * buildings + b;
                    long staff = 0;
                    for (int o = 0; o < DataCounts.Occupations; o++)
                        staff += est.StaffTarget[e * DataCounts.Occupations + o];
                    jobs += staff;
                    if (IsFillerBuilding(data, b, filler))
                        fillerJobs += staff;
                }
                if (fillerJobs == 0 || jobs == target)
                    continue;
                Fixed factor = Fixed.FromInt(System.Math.Max(0, target - (jobs - fillerJobs))) / Fixed.FromInt(fillerJobs);
                factor = Fixed.Max(MinStep, Fixed.Min(MaxStep, factor));
                for (int l = 0; l < lines; l++)
                    if (filler[data.Lines.Output[l]])
                        ScaleLine(state, s, l, factor);
            }
        }

        private static bool IsFillerBuilding(StaticData data, int building, bool[] filler)
        {
            int start = data.Buildings.LineStart[building];
            for (int l = start; l < start + data.Buildings.LineCount[building]; l++)
                if (!filler[data.Lines.Output[l]])
                    return false;
            return true;
        }

        /// <summary>Multiplies a state's capital on a line by <paramref name="factor"/>, with working cash as at generation.</summary>
        private static void ScaleLine(SimState state, int s, int line, Fixed factor)
        {
            var data = state.Data;
            int building = data.Lines.Building[line];
            int corporation = state.States.Owner[s] * data.Buildings.Count + building;
            for (int slot = 0; slot < DataCounts.GenerationsPerLine; slot++)
            {
                int k = (s * data.Lines.Count + line) * DataCounts.GenerationsPerLine + slot;
                Fixed added = state.Establishments.Capital[k] * factor - state.Establishments.Capital[k];
                state.Establishments.Capital[k] += added;
                state.Corporations.Cash[corporation] += added * Fixed.FromRatio(2, 100);
            }
        }

        /// <summary>
        /// Reshapes each identity group's working occupations (all but military and capitalists) to
        /// the mix of its state's jobs, keeping the group's size. Education shares stay those of
        /// the occupation.
        /// </summary>
        private static void MatchOccupations(SimState state)
        {
            var est = state.Establishments;
            var pops = state.Pops;
            int buildings = state.Data.Buildings.Count;
            var jobs = new long[DataCounts.Occupations];
            for (int s = 0; s < state.States.Count; s++)
            {
                System.Array.Clear(jobs, 0, jobs.Length);
                long total = 0;
                for (int k = s * buildings * DataCounts.Occupations; k < (s + 1) * buildings * DataCounts.Occupations; k++)
                {
                    int o = k % DataCounts.Occupations;
                    if (!Staffs(o))
                        continue;
                    jobs[o] += est.StaffTarget[k];
                    total += est.StaffTarget[k];
                }
                if (total == 0)
                    continue;
                int end = state.States.PopStart[s] + state.States.PopCount[s];
                for (int first = state.States.PopStart[s]; first < end; first += DataCounts.Occupations)
                {
                    long working = 0;
                    for (int o = 0; o < DataCounts.Occupations; o++)
                        if (Staffs(o))
                            working += pops.Size[first + o];
                    long placed = 0;
                    for (int o = 0; o < DataCounts.Occupations; o++)
                    {
                        if (!Staffs(o))
                            continue;
                        long size = working * jobs[o] / total;
                        pops.Size[first + o] = (int)size;
                        placed += size;
                    }
                    pops.Size[first + (int)Occupation.ServiceWorkers] += (int)(working - placed);
                }
            }
        }

        /// <summary>
        /// Moves each nation's wages toward <see cref="TargetLabourShare"/> of its establishments'
        /// value added at reference prices (at most <see cref="MaxStep"/> each way a pass), and sets
        /// its capitalists' income to <see cref="Payout"/> of the rest.
        /// </summary>
        private static void ScaleWages(SimState state, Fixed[] payout)
        {
            var data = state.Data;
            var est = state.Establishments;
            int buildings = data.Buildings.Count;
            var valueAdded = new Fixed[state.NationCount];
            var wages = new Fixed[state.NationCount];
            Fixed days = Fixed.FromInt(SimCalendar.TicksPerYear);
            for (int e = 0; e < est.Count; e++)
            {
                Fixed utilisation = Production.Utilisation(state, e);
                if (utilisation < Fixed.Zero)
                    continue;
                int s = e / buildings, nation = state.States.Owner[s];
                valueAdded[nation] += Production.RunEstablishment(state, e, utilisation, default) * days;
                for (int o = 0; o < DataCounts.Occupations; o++)
                    wages[nation] += state.States.Wage[s * DataCounts.Occupations + o] * Fixed.FromInt(est.Staff[e * DataCounts.Occupations + o]);
            }

            var factor = new Fixed[state.NationCount];
            for (int n = 0; n < state.NationCount; n++)
            {
                factor[n] = Fixed.One;
                if (wages[n] > Fixed.Zero && valueAdded[n] > Fixed.Zero)
                    factor[n] = Fixed.Max(MinStep, Fixed.Min(MaxStep, valueAdded[n] * TargetLabourShare / wages[n]));
                payout[n] = Fixed.Max(Fixed.Zero, valueAdded[n] - wages[n] * factor[n]) * Payout;
            }
            for (int s = 0; s < state.States.Count; s++)
                for (int o = 0; o < DataCounts.Occupations; o++)
                    state.States.Wage[s * DataCounts.Occupations + o] *= factor[state.States.Owner[s]];
        }
    }
}
