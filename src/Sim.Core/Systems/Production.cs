using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Daily, every establishment: produce, and post the day's revenue, material costs and
    /// wages to the owners' cash (Phase 1 spec 5.1–5.3, 8.4; D5 in docs/phase1-plan.md).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Output.</b> Each line row and generation slot with capital runs levels = K ÷ (κ ×
    /// 1,000,000) at the establishment's utilisation u, the smallest staff ÷ target over the
    /// occupations it needs (capped at 1). Output = levels × u × Q × (1 + a_g). Inputs scale
    /// with output. Automation is clamped to each generation's ceiling, both parts in proportion.
    /// </para>
    /// <para>
    /// <b>Running costs</b> follow a = a_d + a_g (spec 5.3): electricity = levels × u × draw ×
    /// (1 + 0.3a), fixed for data centres; compute = output value × a × 0.5% (physical path) or
    /// 3% (cognitive), times the generation's compute multiplier; machinery or tool upkeep =
    /// installed levels × (upkeep₀ + (upkeep₁₀₀ − upkeep₀) a); robots = installed levels ×
    /// robots₁₀₀ × max(0, 2a − 1). Upkeep is paid on installed capacity whether it runs or not.
    /// </para>
    /// <para>
    /// <b>Wages</b> = staff × the state's yearly wage ÷ 360 × (1 + 0.5 a_g) (spec 8.4).
    /// </para>
    /// <para>
    /// STOPGAP(SG-011): until markets arrive (M2), output is sold and every input bought at
    /// reference price, from and to nobody, so production is never short of inputs and money
    /// isn't conserved. Wages leave the owners' cash but don't reach pops until M3.
    /// </para>
    /// <para>No allocation. Idle establishments (no staff target) are skipped.</para>
    /// </remarks>
    public static class Production
    {
        private static readonly Fixed LevelCapital = Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);
        private static readonly Fixed PhysicalComputeShare = Fixed.FromRatio(5, 1000);
        private static readonly Fixed CognitiveComputeShare = Fixed.FromRatio(3, 100);
        private static readonly Fixed WagePremiumPerAugmentation = Fixed.FromRatio(1, 2);
        private static readonly Fixed Two = Fixed.FromInt(2);

        public static void Daily(SimState state)
        {
            var est = state.Establishments;
            var corporations = state.Corporations;
            int buildings = state.Data.Buildings.Count;
            for (int s = 0; s < state.States.Count; s++)
            {
                for (int e = s * buildings; e < (s + 1) * buildings; e++)
                {
                    Fixed utilisation = Utilisation(state, e);
                    if (utilisation < Fixed.Zero)
                        continue; // idle
                    Fixed profit = RunEstablishment(state, e, utilisation, Span<Fixed>.Empty) - DailyWages(state, e);
                    for (int k = 0; k < EstablishmentStore.MaxOwners; k++)
                    {
                        int owner = est.Owner[e * EstablishmentStore.MaxOwners + k];
                        if (owner >= 0)
                            corporations.Cash[owner] += profit * est.OwnerShare[e * EstablishmentStore.MaxOwners + k];
                    }
                }
            }
        }

        /// <summary>
        /// The share of capacity the establishment's staff can run: the smallest staff ÷ target
        /// over occupations with a target, at most 1. -1 if it has no staff target (idle).
        /// </summary>
        public static Fixed Utilisation(SimState state, int e)
        {
            var est = state.Establishments;
            Fixed utilisation = Fixed.One;
            bool any = false;
            for (int k = e * DataCounts.Occupations; k < (e + 1) * DataCounts.Occupations; k++)
            {
                int target = est.StaffTarget[k];
                if (target == 0)
                    continue;
                any = true;
                int staff = est.Staff[k];
                if (staff < target)
                    utilisation = Fixed.Min(utilisation, Fixed.FromRatio(staff, target));
            }
            return any ? utilisation : -Fixed.One;
        }

        /// <summary>The day's wage bill: staff × yearly wage ÷ 360 × (1 + 0.5 a_g).</summary>
        public static Fixed DailyWages(SimState state, int e)
        {
            var est = state.Establishments;
            int stateId = e / state.Data.Buildings.Count;
            Fixed yearly = Fixed.Zero;
            for (int o = 0; o < DataCounts.Occupations; o++)
            {
                int staff = est.Staff[e * DataCounts.Occupations + o];
                if (staff != 0)
                    yearly += state.States.Wage[stateId * DataCounts.Occupations + o] * staff;
            }
            Fixed premium = Fixed.One + WagePremiumPerAugmentation * est.AutomationAugmentation[e];
            return yearly * premium / SimCalendar.TicksPerYear;
        }

        /// <summary>
        /// Runs one establishment for a day at <paramref name="utilisation"/> and returns the
        /// value of its output less its inputs, electricity, compute, upkeep and robots, all at
        /// reference price. If <paramref name="flows"/> is not empty (one entry per product), adds
        /// the physical quantities to it: output positive, everything used negative.
        /// </summary>
        public static Fixed RunEstablishment(SimState state, int e, Fixed utilisation, Span<Fixed> flows)
        {
            var data = state.Data;
            var lines = data.Lines;
            var recipes = data.Recipes;
            var prices = data.Products.ReferencePrice;
            var est = state.Establishments;
            bool record = !flows.IsEmpty;
            int buildings = data.Buildings.Count;
            int stateId = e / buildings;
            int building = e - stateId * buildings;
            Fixed ad = est.AutomationDisplacement[e];
            Fixed ag = est.AutomationAugmentation[e];
            int electricity = recipes.ElectricityProduct;
            int compute = recipes.ComputeProduct;
            int robots = recipes.RobotsProduct;

            Fixed value = Fixed.Zero;
            int lineEnd = data.Buildings.LineStart[building] + data.Buildings.LineCount[building];
            for (int line = data.Buildings.LineStart[building]; line < lineEnd; line++)
            {
                int row = stateId * lines.Count + line;
                Fixed kappa = data.CapitalClasses.Kappa[lines.CapitalClass[line]];
                Fixed computeShare = lines.Path[line] == AutomationPath.Cognitive ? CognitiveComputeShare : PhysicalComputeShare;
                for (int slot = 0; slot < lines.GenerationCount[line]; slot++)
                {
                    Fixed capital = est.Capital[row * DataCounts.GenerationsPerLine + slot];
                    if (capital == Fixed.Zero)
                        continue;
                    int g = lines.GenerationStart[line] + slot;

                    // Automation within this generation's ceiling.
                    Fixed ceiling = data.Generations.AutomationCeiling[g];
                    Fixed adEff = ad, agEff = ag;
                    if (ad + ag > ceiling)
                    {
                        adEff = ad * ceiling / (ad + ag);
                        agEff = ag * ceiling / (ad + ag);
                    }
                    Fixed a = adEff + agEff;

                    Fixed installed = capital / kappa / CapitalClassTable.MoneyUnitsPerLevelYear;
                    Fixed running = installed * utilisation;
                    Fixed scale = running * (Fixed.One + agEff); // output and inputs per level run

                    // Output.
                    int output = lines.Output[line];
                    Fixed outQty = scale * recipes.OutputQty[g];
                    Fixed outValue = outQty * prices[output];
                    value += outValue;
                    if (record) flows[output] += outQty;

                    // Inputs.
                    int inEnd = recipes.InputStart[g] + recipes.InputCount[g];
                    for (int i = recipes.InputStart[g]; i < inEnd; i++)
                    {
                        int product = recipes.InputProduct[i];
                        Fixed qty = scale * recipes.InputQty[i];
                        value -= qty * prices[product];
                        if (record) flows[product] -= qty;
                    }

                    // Electricity: draw × (1 + rise × a), on capacity run.
                    Fixed power = running * recipes.ElectricityAt0[g] * (Fixed.One + recipes.ElectricityAutomationRise[g] * a);
                    value -= power * prices[electricity];
                    if (record) flows[electricity] -= power;

                    // Compute: a share of output value, bought at reference price.
                    Fixed computeCost = outValue * computeShare * a * recipes.ComputeMultiplier[g];
                    value -= computeCost;
                    if (record) flows[compute] -= computeCost / prices[compute];

                    // Upkeep on installed capacity: machinery or tools, and robots.
                    int upkeepProduct = lines.UpkeepProduct[line];
                    Fixed upkeep = installed * (recipes.UpkeepAt0[g] + (recipes.UpkeepAt100[g] - recipes.UpkeepAt0[g]) * a);
                    value -= upkeep * prices[upkeepProduct];
                    if (record) flows[upkeepProduct] -= upkeep;

                    Fixed robotShare = Fixed.Max(Fixed.Zero, Two * a - Fixed.One);
                    if (robotShare != Fixed.Zero)
                    {
                        Fixed robotQty = installed * recipes.RobotsAt100[g] * robotShare;
                        value -= robotQty * prices[robots];
                        if (record) flows[robots] -= robotQty;
                    }
                }
            }
            return value;
        }
    }
}
