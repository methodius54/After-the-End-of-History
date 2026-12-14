using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Daily, every establishment: produce from input stock into output stock, then offer
    /// output and order inputs for <see cref="Markets"/> to clear (Phase 1 spec 5.1–5.3, 8.4,
    /// 9.4, 16). Posts wages and the non-market part of the day's profit to the owners' cash.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Output.</b> Each line row and generation slot with capital runs levels = K ÷ (κ ×
    /// 1,000,000) at the establishment's utilisation u, the smallest staff ÷ target over the
    /// occupations it needs (capped at 1), times its input share: the scarcest recipe input's
    /// stock ÷ a full day's need, capped at 1 (output = min(capacity, staff, inputs)). Output =
    /// levels × u × input share × Q × (1 + a_g). Inputs scale with output. Automation is clamped
    /// to each generation's ceiling, both parts in proportion.
    /// </para>
    /// <para>
    /// <b>Running costs</b> follow a = a_d + a_g (spec 5.3): electricity = levels run × draw ×
    /// (1 + 0.3a), fixed for data centres; compute = output value × a × 0.5% (physical path) or
    /// 3% (cognitive), times the generation's compute multiplier; machinery or tool upkeep =
    /// installed levels × (upkeep₀ + (upkeep₁₀₀ − upkeep₀) a); robots = installed levels ×
    /// robots₁₀₀ × max(0, 2a − 1). Upkeep is drawn from stock on installed capacity whether it
    /// runs or not; running short of it doesn't stop output (its wear effect arrives in M4).
    /// </para>
    /// <para>
    /// <b>Stock.</b> Goods and housing output goes into the line row's output stock, capped at
    /// 30 days of capacity (the excess is written off). The offer is today's output plus a
    /// tenth of carried stock. Input stock aims at <see cref="InputStockDays"/> of a full day's
    /// use; the order is a day's use plus a tenth of the gap to target.
    /// </para>
    /// <para>
    /// <b>Wages</b> = staff × the state's yearly wage ÷ 360 × (1 + 0.5 a_g) (spec 8.4).
    /// </para>
    /// <para>
    /// <b>Networks</b> (electricity, compute, telecoms) can't be stored: an establishment draws
    /// them as it runs, bought in their regional markets, and runs no faster than yesterday's
    /// fill of each network it draws (today's is known only after the markets clear).
    /// </para>
    /// <para>
    /// STOPGAP(SG-011): services are still sold and bought at reference price, from and to
    /// nobody, until M2.4b. Wages leave the owners' cash but don't reach pops until M3.
    /// </para>
    /// <para>No allocation. Idle establishments (no staff target) are skipped.</para>
    /// </remarks>
    public static class Production
    {
        private static readonly Fixed PhysicalComputeShare = Fixed.FromRatio(5, 1000);
        private static readonly Fixed CognitiveComputeShare = Fixed.FromRatio(3, 100);
        private static readonly Fixed WagePremiumPerAugmentation = Fixed.FromRatio(1, 2);
        private static readonly Fixed Two = Fixed.FromInt(2);

        /// <summary>
        /// Input stock an establishment aims to hold, in days of use: the spec's just-in-time end
        /// (spec 16: 10 to 60 days, set per corporation). STOPGAP(SG-013): a test value until
        /// corporations choose it (M4 and the resilience work).
        /// </summary>
        public const int InputStockDays = 10;
        /// <summary>Output stock is capped at this many days of capacity; the excess is written off (spec 9.4).</summary>
        public const int OutputStockDays = 30;
        /// <summary>
        /// Stock gaps close over this many days: buyers order a tenth of their shortfall below
        /// target a day, and sellers offer a tenth of carried stock a day. Without it a 30-day
        /// stock offered at once would swamp a market that balances day to day.
        /// STOPGAP(SG-013): a test value; the spec doesn't say how fast stock is offered.
        /// </summary>
        public const int StockAdjustmentDays = 10;

        public static void Daily(SimState state)
        {
            var data = state.Data;
            var est = state.Establishments;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var slots = data.StockSlots;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;

            System.Array.Clear(markets.Supply, 0, markets.Supply.Length);
            System.Array.Clear(markets.Demand, 0, markets.Demand.Length);

            // Per-establishment work space, allocated on the stack once for the whole job.
            Span<Fixed> need = stackalloc Fixed[slots.MaxSlotsPerBuilding];
            Span<Fixed> upkeep = stackalloc Fixed[slots.MaxSlotsPerBuilding];
            Span<Fixed> carried = stackalloc Fixed[slots.MaxLinesPerBuilding];
            int networkCount = data.Networks.Count;
            Span<Fixed> networkDraw = stackalloc Fixed[networkCount];

            for (int s = 0; s < state.States.Count; s++)
            {
                for (int b = 0; b < buildings; b++)
                {
                    int e = s * buildings + b;
                    int lineStart = data.Buildings.LineStart[b];
                    int lineCount = data.Buildings.LineCount[b];
                    int slotCount = slots.BuildingCount[b];
                    int stockStart = s * slots.TotalSlots + slots.BuildingStart[b];

                    Fixed utilisation = Utilisation(state, e);
                    if (utilisation < Fixed.Zero)
                    {
                        // Idle: offers and orders nothing.
                        for (int l = 0; l < lineCount; l++)
                            scratch.Offer[s * lines + lineStart + l] = Fixed.Zero;
                        for (int k = 0; k < slotCount; k++)
                            scratch.Order[stockStart + k] = Fixed.Zero;
                        for (int n = 0; n < networkCount; n++)
                            scratch.NetworkOrder[e * networkCount + n] = Fixed.Zero;
                        continue;
                    }

                    // 1. What a full day would use, per stock slot, and carried output stock
                    //    (written off above the cap).
                    need.Slice(0, slotCount).Clear();
                    upkeep.Slice(0, slotCount).Clear();
                    Needs(state, e, utilisation, need, upkeep, carried);
                    for (int l = 0; l < lineCount; l++)
                    {
                        int row = s * lines + lineStart + l;
                        carried[l] = Fixed.Min(est.OutputStock[row], carried[l] * OutputStockDays);
                        est.OutputStock[row] = carried[l];
                    }

                    // 2. Input-limited share: the scarcest recipe input in stock (upkeep never limits).
                    Fixed inputShare = Fixed.One;
                    for (int k = 0; k < slotCount; k++)
                        if (need[k] > Fixed.Zero)
                            inputShare = Fixed.Min(inputShare, est.InputStock[stockStart + k] / need[k]);

                    // 3. Network-limited share: yesterday's fill of each network the building draws
                    //    (today's isn't known until the markets clear, after production).
                    Fixed share = inputShare;
                    int draws = data.Networks.BuildingDraws[b];
                    for (int n = 0; n < networkCount; n++)
                        if ((draws & (1 << n)) != 0)
                            share = Fixed.Min(share, markets.FillRatio[Markets.RegionalMarket(state, s, data.Networks.Product[n])]);

                    // 4. Run: output into stock (goods, housing, networks) or sold at reference
                    //    (services); network draws are bought in their markets.
                    networkDraw.Clear();
                    Fixed profit = Run(state, e, utilisation, share, Span<Fixed>.Empty, networkDraw, viaMarkets: true)
                        - DailyWages(state, e);
                    PayOwners(state, e, profit);

                    // Order what the networks would supply at the input-limited share, so a
                    // network's fill measures what it can carry rather than chasing yesterday's.
                    for (int n = 0; n < networkCount; n++)
                    {
                        Fixed order = share == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(networkDraw[n], inputShare, share);
                        scratch.NetworkOrder[e * networkCount + n] = order;
                        if (order != Fixed.Zero)
                            markets.Demand[Markets.RegionalMarket(state, s, data.Networks.Product[n])] += order;
                    }

                    // 5. Use stock, then order to bring it back to target.
                    for (int k = 0; k < slotCount; k++)
                    {
                        int row = stockStart + k;
                        Fixed before = est.InputStock[row];
                        Fixed used = need[k] * share;
                        used += Fixed.Min(before - used, upkeep[k]); // unpaid upkeep is M4's wear
                        est.InputStock[row] = before - used;
                        Fixed daily = need[k] + upkeep[k];
                        Fixed order = Fixed.Max(Fixed.Zero, daily + (daily * InputStockDays - before) / StockAdjustmentDays);
                        scratch.Order[row] = order;
                        if (order != Fixed.Zero)
                            markets.Demand[Markets.RegionalMarket(state, s, slots.SlotProduct[slots.BuildingStart[b] + k])] += order;
                    }

                    // 6. Offer today's output and a tenth of carried stock.
                    for (int l = 0; l < lineCount; l++)
                    {
                        int row = s * lines + lineStart + l;
                        int m = Markets.OutputMarket(state, s, data.Lines.Output[lineStart + l]);
                        Fixed offer = m < 0 ? Fixed.Zero : est.OutputStock[row] - carried[l] + carried[l] / StockAdjustmentDays;
                        scratch.Offer[row] = offer;
                        if (offer != Fixed.Zero)
                            markets.Supply[m] += offer;
                    }
                }
            }
        }

        /// <summary>Adds <paramref name="amount"/> (may be negative) to the owners' cash, by share.</summary>
        public static void PayOwners(SimState state, int e, Fixed amount)
        {
            var est = state.Establishments;
            for (int k = 0; k < EstablishmentStore.MaxOwners; k++)
            {
                int owner = est.Owner[e * EstablishmentStore.MaxOwners + k];
                if (owner >= 0)
                    state.Corporations.Cash[owner] += amount * est.OwnerShare[e * EstablishmentStore.MaxOwners + k];
            }
        }

        /// <summary>
        /// A full day's use of each stock slot at <paramref name="utilisation"/>: recipe inputs
        /// into <paramref name="need"/>, upkeep and robots into <paramref name="upkeep"/> (both
        /// indexed by the building's slot, added to). <paramref name="capacity"/> gets each line's
        /// output a day at full staffing, by line within the building.
        /// </summary>
        public static void Needs(SimState state, int e, Fixed utilisation, Span<Fixed> need, Span<Fixed> upkeep, Span<Fixed> capacity)
        {
            var data = state.Data;
            var lines = data.Lines;
            var recipes = data.Recipes;
            var slots = data.StockSlots;
            var est = state.Establishments;
            int buildings = data.Buildings.Count;
            int stateId = e / buildings;
            int building = e - stateId * buildings;
            Fixed ad = est.AutomationDisplacement[e];
            Fixed ag = est.AutomationAugmentation[e];
            int robotsSlot = slots.RobotsSlot[building];

            int lineStart = data.Buildings.LineStart[building];
            int lineEnd = lineStart + data.Buildings.LineCount[building];
            for (int line = lineStart; line < lineEnd; line++)
            {
                capacity[line - lineStart] = Fixed.Zero;
                int row = stateId * lines.Count + line;
                Fixed kappa = data.CapitalClasses.Kappa[lines.CapitalClass[line]];
                for (int slot = 0; slot < lines.GenerationCount[line]; slot++)
                {
                    Fixed capital = est.Capital[row * DataCounts.GenerationsPerLine + slot];
                    if (capital == Fixed.Zero)
                        continue;
                    int g = lines.GenerationStart[line] + slot;
                    ClampAutomation(data.Generations.AutomationCeiling[g], ad, ag, out _, out Fixed agEff, out Fixed a);
                    Fixed installed = capital / kappa / CapitalClassTable.MoneyUnitsPerLevelYear;
                    Fixed perLevel = Fixed.One + agEff;
                    Fixed scale = installed * utilisation * perLevel;
                    capacity[line - lineStart] += installed * perLevel * recipes.OutputQty[g];

                    int inEnd = recipes.InputStart[g] + recipes.InputCount[g];
                    for (int i = recipes.InputStart[g]; i < inEnd; i++)
                    {
                        int k = slots.RecipeInputSlot[i];
                        if (k >= 0)
                            need[k] += scale * recipes.InputQty[i];
                    }
                    upkeep[slots.UpkeepSlot[line]] += installed * (recipes.UpkeepAt0[g] + (recipes.UpkeepAt100[g] - recipes.UpkeepAt0[g]) * a);
                    Fixed robotShare = Fixed.Max(Fixed.Zero, Two * a - Fixed.One);
                    if (robotShare != Fixed.Zero && robotsSlot >= 0)
                        upkeep[robotsSlot] += installed * recipes.RobotsAt100[g] * robotShare;
                }
            }
        }

        /// <summary>Automation within a generation's ceiling: both parts shrink in proportion (spec 5.2, 5.3).</summary>
        private static void ClampAutomation(Fixed ceiling, Fixed ad, Fixed ag, out Fixed adEff, out Fixed agEff, out Fixed total)
        {
            adEff = ad;
            agEff = ag;
            if (ad + ag > ceiling)
            {
                adEff = ad * ceiling / (ad + ag);
                agEff = ag * ceiling / (ad + ag);
            }
            total = adEff + agEff;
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
        /// One line of an establishment for a day at <paramref name="utilisation"/>, with no
        /// input shortage: returns what its inputs, electricity, compute, upkeep and robots cost
        /// at today's prices (goods at the blend of the establishment's contract price and the
        /// regional market price, networks at the regional market price, services at reference,
        /// STOPGAP(SG-011)), and gives its output quantity and that output's value
        /// at reference price. Wages and the cost of capital are left to the caller. Changes
        /// nothing. The same recipe arithmetic as <see cref="RunEstablishment"/>, which a test
        /// checks at reference prices.
        /// </summary>
        public static Fixed LineCost(SimState state, int e, int line, Fixed utilisation, out Fixed outputQty, out Fixed outputValueAtReference)
        {
            var data = state.Data;
            var lines = data.Lines;
            var recipes = data.Recipes;
            var prices = data.Products.ReferencePrice;
            var est = state.Establishments;
            int stateId = e / data.Buildings.Count;
            int building = e - stateId * data.Buildings.Count;
            Fixed ad = est.AutomationDisplacement[e];
            Fixed ag = est.AutomationAugmentation[e];
            int row = stateId * lines.Count + line;
            int output = lines.Output[line];
            Fixed kappa = data.CapitalClasses.Kappa[lines.CapitalClass[line]];
            Fixed computeShare = lines.Path[line] == AutomationPath.Cognitive ? CognitiveComputeShare : PhysicalComputeShare;

            Fixed cost = Fixed.Zero;
            outputQty = Fixed.Zero;
            outputValueAtReference = Fixed.Zero;
            for (int slot = 0; slot < lines.GenerationCount[line]; slot++)
            {
                Fixed capital = est.Capital[row * DataCounts.GenerationsPerLine + slot];
                if (capital == Fixed.Zero)
                    continue;
                int g = lines.GenerationStart[line] + slot;
                ClampAutomation(data.Generations.AutomationCeiling[g], ad, ag, out _, out Fixed agEff, out Fixed a);

                Fixed installed = capital / kappa / CapitalClassTable.MoneyUnitsPerLevelYear;
                Fixed levelsRun = installed * utilisation;
                Fixed scale = levelsRun * (Fixed.One + agEff);

                Fixed outQty = scale * recipes.OutputQty[g];
                Fixed outValue = outQty * prices[output];
                outputQty += outQty;
                outputValueAtReference += outValue;

                int inEnd = recipes.InputStart[g] + recipes.InputCount[g];
                for (int i = recipes.InputStart[g]; i < inEnd; i++)
                    cost += TodaysValue(state, stateId, building, recipes.InputProduct[i], scale * recipes.InputQty[i]);

                Fixed power = levelsRun * recipes.ElectricityAt0[g] * (Fixed.One + recipes.ElectricityAutomationRise[g] * a);
                cost += TodaysValue(state, stateId, building, recipes.ElectricityProduct, power);
                cost += TodaysValue(state, stateId, building, recipes.ComputeProduct,
                    outValue * computeShare * a * recipes.ComputeMultiplier[g] / prices[recipes.ComputeProduct]);

                Fixed upkeep = installed * (recipes.UpkeepAt0[g] + (recipes.UpkeepAt100[g] - recipes.UpkeepAt0[g]) * a);
                cost += TodaysValue(state, stateId, building, lines.UpkeepProduct[line], upkeep);
                Fixed robotShare = Fixed.Max(Fixed.Zero, Two * a - Fixed.One);
                if (robotShare != Fixed.Zero)
                    cost += TodaysValue(state, stateId, building, recipes.RobotsProduct, installed * recipes.RobotsAt100[g] * robotShare);
            }
            return cost;
        }

        /// <summary>
        /// What <paramref name="qty"/> of a product costs the establishment today: goods at its
        /// blend of contract and market price (<see cref="Contracts.BlendedPrice"/>), networks at the
        /// regional market price, services at reference (STOPGAP(SG-011), until M2.4b).
        /// </summary>
        private static Fixed TodaysValue(SimState state, int stateId, int building, int product, Fixed qty)
        {
            var products = state.Data.Products;
            if (products.Kind[product] == ProductKind.Network)
                return Fixed.MulDiv(qty, state.Markets.Price[Markets.RegionalMarket(state, stateId, product)], products.Batch[product]);
            if (!StockSlotTable.IsStockable(products, product))
                return qty * products.ReferencePrice[product];
            var slots = state.Data.StockSlots;
            int m = Markets.RegionalMarket(state, stateId, product);
            int start = slots.BuildingStart[building];
            for (int k = start; k < start + slots.BuildingCount[building]; k++)
                if (slots.SlotProduct[k] == product)
                    return Fixed.MulDiv(qty, Contracts.BlendedPrice(state, stateId * slots.TotalSlots + k, m, product), products.Batch[product]);
            return Fixed.MulDiv(qty, state.Markets.Price[m], products.Batch[product]);
        }

        /// <summary>
        /// Runs one establishment for a day at <paramref name="utilisation"/>, with no input
        /// shortage, and returns the value of its output less its inputs, electricity, compute,
        /// upkeep and robots, all at reference price. Changes nothing. If <paramref name="flows"/>
        /// is not empty (one entry per product), adds the physical quantities to it: output
        /// positive, everything used negative. The reference for hand checks and for sizing the
        /// test world.
        /// </summary>
        public static Fixed RunEstablishment(SimState state, int e, Fixed utilisation, Span<Fixed> flows) =>
            Run(state, e, utilisation, Fixed.One, flows, Span<Fixed>.Empty, viaMarkets: false);

        /// <summary>
        /// One day of output at <paramref name="utilisation"/> × <paramref name="inputShare"/>.
        /// With <paramref name="viaMarkets"/>, goods, housing and network output goes into output
        /// stock and stockable inputs, upkeep and robots are left out of the value (bought in
        /// markets and drawn from stock by the caller); network draws are added to
        /// <paramref name="networkDraw"/> for the caller to order; services are still valued at
        /// reference price (STOPGAP(SG-011), until M2.4b). Without it, nothing changes and
        /// everything is valued at reference price.
        /// </summary>
        private static Fixed Run(SimState state, int e, Fixed utilisation, Fixed inputShare, Span<Fixed> flows, Span<Fixed> networkDraw, bool viaMarkets)
        {
            var data = state.Data;
            var lines = data.Lines;
            var recipes = data.Recipes;
            var products = data.Products;
            var prices = products.ReferencePrice;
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
            Fixed running = utilisation * inputShare;
            var networks = data.Networks;

            Fixed value = Fixed.Zero;
            int lineEnd = data.Buildings.LineStart[building] + data.Buildings.LineCount[building];
            for (int line = data.Buildings.LineStart[building]; line < lineEnd; line++)
            {
                int row = stateId * lines.Count + line;
                int output = lines.Output[line];
                bool outputToStock = viaMarkets && Markets.OutputMarket(state, stateId, output) >= 0;
                Fixed kappa = data.CapitalClasses.Kappa[lines.CapitalClass[line]];
                Fixed computeShare = lines.Path[line] == AutomationPath.Cognitive ? CognitiveComputeShare : PhysicalComputeShare;
                for (int slot = 0; slot < lines.GenerationCount[line]; slot++)
                {
                    Fixed capital = est.Capital[row * DataCounts.GenerationsPerLine + slot];
                    if (capital == Fixed.Zero)
                        continue;
                    int g = lines.GenerationStart[line] + slot;
                    ClampAutomation(data.Generations.AutomationCeiling[g], ad, ag, out _, out Fixed agEff, out Fixed a);

                    Fixed installed = capital / kappa / CapitalClassTable.MoneyUnitsPerLevelYear;
                    Fixed levelsRun = installed * running;
                    Fixed scale = levelsRun * (Fixed.One + agEff); // output and inputs per level run

                    // Output. Compute is priced on output value at reference either way.
                    Fixed outQty = scale * recipes.OutputQty[g];
                    Fixed outValue = outQty * prices[output];
                    if (outputToStock)
                        est.OutputStock[row] += outQty;
                    else
                        value += outValue;
                    if (record) flows[output] += outQty;

                    // Inputs.
                    int inEnd = recipes.InputStart[g] + recipes.InputCount[g];
                    for (int i = recipes.InputStart[g]; i < inEnd; i++)
                    {
                        int product = recipes.InputProduct[i];
                        Fixed qty = scale * recipes.InputQty[i];
                        if (viaMarkets && networks.IndexOf[product] >= 0)
                            networkDraw[networks.IndexOf[product]] += qty;
                        else if (!viaMarkets || !StockSlotTable.IsStockable(products, product))
                            value -= qty * prices[product];
                        if (record) flows[product] -= qty;
                    }

                    // Electricity: draw × (1 + rise × a), on capacity run.
                    Fixed power = levelsRun * recipes.ElectricityAt0[g] * (Fixed.One + recipes.ElectricityAutomationRise[g] * a);
                    if (viaMarkets)
                        networkDraw[networks.IndexOf[electricity]] += power;
                    else
                        value -= power * prices[electricity];
                    if (record) flows[electricity] -= power;

                    // Compute: a share of output value, bought at reference price.
                    Fixed computeCost = outValue * computeShare * a * recipes.ComputeMultiplier[g];
                    if (viaMarkets)
                        networkDraw[networks.IndexOf[compute]] += computeCost / prices[compute];
                    else
                        value -= computeCost;
                    if (record) flows[compute] -= computeCost / prices[compute];

                    // Upkeep on installed capacity: machinery or tools, and robots.
                    int upkeepProduct = lines.UpkeepProduct[line];
                    Fixed upkeep = installed * (recipes.UpkeepAt0[g] + (recipes.UpkeepAt100[g] - recipes.UpkeepAt0[g]) * a);
                    if (!viaMarkets)
                        value -= upkeep * prices[upkeepProduct];
                    if (record) flows[upkeepProduct] -= upkeep;

                    Fixed robotShare = Fixed.Max(Fixed.Zero, Two * a - Fixed.One);
                    if (robotShare != Fixed.Zero)
                    {
                        Fixed robotQty = installed * recipes.RobotsAt100[g] * robotShare;
                        if (!viaMarkets)
                            value -= robotQty * prices[robots];
                        if (record) flows[robots] -= robotQty;
                    }
                }
            }
            return value;
        }
    }
}
