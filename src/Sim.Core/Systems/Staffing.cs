using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Weekly, per state: each establishment's staff target by occupation (Phase 1 spec 5.3,
    /// 5.4), then hiring from the state's labour force.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Target.</b> For each line row and generation slot with capital: levels = capital ÷
    /// (κ × 1,000,000); staff per level = staff₀^(1 − a_d) × staff₁₀₀^(a_d), which is the spec's
    /// staff₀ × (staff₁₀₀ / staff₀)^a_d written so the rounding happens on the large number;
    /// the occupation mix moves linearly from the 0% mix to the 100% mix with a_d. Automation
    /// is clamped to the generation's ceiling: if a_d + a_g exceeds it, both shrink in
    /// proportion. Targets are whole people, truncated.
    /// </para>
    /// <para>
    /// <b>Hiring.</b> STOPGAP(SG-010): until M3's labour market, each occupation's labour force
    /// (pop size × working share, summed over the state's pops of that occupation) is shared
    /// among the state's establishments in proportion to their targets, capped at the target.
    /// Nobody is hired across state lines, and wages don't affect who gets staff.
    /// </para>
    /// <para>No allocation: the per-occupation totals live on the stack.</para>
    /// </remarks>
    public static class Staffing
    {
        private static readonly Fixed LevelCapital = Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);

        public static void WeeklyState(SimState state, int stateId)
        {
            var data = state.Data;
            var est = state.Establishments;
            int buildings = data.Buildings.Count;
            int first = stateId * buildings;

            // Pass 1: targets, and the state's total demand per occupation.
            System.Span<long> demand = stackalloc long[DataCounts.Occupations];
            for (int e = first; e < first + buildings; e++)
            {
                SetTarget(state, e, stateId, e - first);
                for (int o = 0; o < DataCounts.Occupations; o++)
                    demand[o] += est.StaffTarget[e * DataCounts.Occupations + o];
            }

            // The state's labour force per occupation.
            System.Span<long> supply = stackalloc long[DataCounts.Occupations];
            var pops = state.Pops;
            int popEnd = state.States.PopStart[stateId] + state.States.PopCount[stateId];
            for (int i = state.States.PopStart[stateId]; i < popEnd; i++)
                supply[pops.Occupation[i]] += (Fixed.FromInt(pops.Size[i]) * pops.WorkingShare[i]).ToLongTruncated();

            // Pass 2: hire. Each establishment gets target × min(1, supply ÷ demand).
            for (int e = first; e < first + buildings; e++)
            {
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    int k = e * DataCounts.Occupations + o;
                    long target = est.StaffTarget[k];
                    est.Staff[k] = demand[o] <= supply[o]
                        ? (int)target
                        : (int)(target * supply[o] / demand[o]); // demand > supply ≥ 0, so demand > 0
                }
            }

            // Pass 3: each pop's share of its occupation's hires, by labour force, shared out
            // exactly (cumulative), so the pops' Employed adds up to the establishments' staff.
            System.Span<long> hired = stackalloc long[DataCounts.Occupations];
            for (int e = first; e < first + buildings; e++)
                for (int o = 0; o < DataCounts.Occupations; o++)
                    hired[o] += est.Staff[e * DataCounts.Occupations + o];
            System.Span<long> labourSoFar = stackalloc long[DataCounts.Occupations];
            System.Span<long> givenSoFar = stackalloc long[DataCounts.Occupations];
            for (int i = state.States.PopStart[stateId]; i < popEnd; i++)
            {
                int o = pops.Occupation[i];
                if (supply[o] == 0)
                {
                    pops.Employed[i] = 0;
                    continue;
                }
                labourSoFar[o] += (Fixed.FromInt(pops.Size[i]) * pops.WorkingShare[i]).ToLongTruncated();
                long upTo = hired[o] * labourSoFar[o] / supply[o];
                pops.Employed[i] = (int)(upTo - givenSoFar[o]);
                givenSoFar[o] = upTo;
            }
        }

        /// <summary>Sets one establishment's staff target at full capacity.</summary>
        private static void SetTarget(SimState state, int e, int stateId, int building)
        {
            var data = state.Data;
            var est = state.Establishments;
            var lines = data.Lines;
            var recipes = data.Recipes;
            Fixed ad = est.AutomationDisplacement[e];
            Fixed ag = est.AutomationAugmentation[e];

            System.Span<long> target = stackalloc long[DataCounts.Occupations];
            int lineStart = data.Buildings.LineStart[building];
            int lineEnd = lineStart + data.Buildings.LineCount[building];
            for (int line = lineStart; line < lineEnd; line++)
            {
                int row = stateId * lines.Count + line;
                Fixed kappaCapital = data.CapitalClasses.Kappa[lines.CapitalClass[line]] * LevelCapital;
                for (int slot = 0; slot < lines.GenerationCount[line]; slot++)
                {
                    Fixed capital = est.Capital[row * DataCounts.GenerationsPerLine + slot];
                    if (capital == Fixed.Zero)
                        continue;
                    int g = lines.GenerationStart[line] + slot;
                    Fixed adEff = ClampedDisplacement(ad, ag, data.Generations.AutomationCeiling[g]);

                    Fixed levels = capital / kappaCapital;
                    Fixed perLevel = StaffPerLevel(recipes, g, adEff);
                    Fixed staff = levels * perLevel;
                    for (int o = 0; o < DataCounts.Occupations; o++)
                    {
                        Fixed m0 = lines.MixAt0[line * DataCounts.Occupations + o];
                        Fixed m100 = lines.MixAt100[line * DataCounts.Occupations + o];
                        Fixed mix = m0 + (m100 - m0) * adEff;
                        if (mix != Fixed.Zero)
                            target[o] += (staff * mix).ToLongTruncated();
                    }
                }
            }
            for (int o = 0; o < DataCounts.Occupations; o++)
                est.StaffTarget[e * DataCounts.Occupations + o] = (int)target[o];
        }

        /// <summary>
        /// Staff per level for generation <paramref name="g"/> at displacement automation
        /// <paramref name="ad"/>: staff₀^(1 − a_d) × staff₁₀₀^(a_d), exact at a_d = 0 and 1.
        /// </summary>
        public static Fixed StaffPerLevel(GenerationRecipeTable recipes, int g, Fixed ad)
        {
            if (ad == Fixed.Zero) return recipes.StaffAt0[g];
            if (ad == Fixed.One) return recipes.StaffAt100[g];
            return FixedMath.Exp((Fixed.One - ad) * recipes.LnStaffAt0[g] + ad * recipes.LnStaffAt100[g]);
        }

        /// <summary>
        /// a_d after clamping a_d + a_g to a generation's automation ceiling, shrinking both in
        /// proportion (spec 5.2: automation applies per generation up to its ceiling).
        /// </summary>
        public static Fixed ClampedDisplacement(Fixed ad, Fixed ag, Fixed ceiling)
        {
            Fixed total = ad + ag;
            return total <= ceiling ? ad : ad * ceiling / total;
        }
    }
}
