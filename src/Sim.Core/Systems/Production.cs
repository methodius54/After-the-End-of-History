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
    /// <b>Services</b> can't be stored either: service output is the state's capacity, and service
    /// inputs are orders, both settled by <see cref="Services"/>. A service shortfall doesn't
    /// stop production (spec 4.2 models it through prices, waiting and outcomes).
    /// </para>
    /// <para>
    /// Wages leave the owners' cash and are recorded by state and occupation in
    /// <c>Scratch.WagesPaid</c>; <c>Systems.Incomes</c> pays them to the employed pops.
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
        /// <summary>Most compute support adds to a service establishment's capacity (spec 4.2, a guess): 10%.</summary>
        public static readonly Fixed ComputeSupport = Fixed.FromRatio(1, 10);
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
            var networks = data.Networks;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            int networkCount = networks.Count;

            System.Array.Clear(markets.Supply, 0, markets.Supply.Length);
            System.Array.Clear(markets.Demand, 0, markets.Demand.Length);
            System.Array.Clear(scratch.ServiceOrder, 0, scratch.ServiceOrder.Length);
            System.Array.Clear(scratch.ServiceOutput, 0, scratch.ServiceOutput.Length);
            System.Array.Clear(scratch.ServiceAutomation, 0, scratch.ServiceAutomation.Length);
            System.Array.Clear(scratch.UnitsMade, 0, scratch.UnitsMade.Length);
            System.Array.Clear(scratch.UnitsUsed, 0, scratch.UnitsUsed.Length);
            System.Array.Clear(scratch.UnitsWrittenOff, 0, scratch.UnitsWrittenOff.Length);
            System.Array.Clear(scratch.WagesPaid, 0, scratch.WagesPaid.Length);
            scratch.MoneyFromNowhere[0] = Fixed.Zero;
            System.Array.Copy(state.Corporations.Cash, scratch.CashAtDayStart, scratch.CashAtDayStart.Length);

            // Per-establishment work space, allocated on the stack once for the whole job.
            Span<Fixed> carried = stackalloc Fixed[slots.MaxLinesPerBuilding];
            Span<Fixed> networkNeed = stackalloc Fixed[networkCount];

            scratch.ActiveCount = 0;

            // Pass 1: every establishment's needs, carried stock, input-limited share and network
            // orders. Network producers aren't held back by network shortages (a power station
            // serves its own load first), so they finish their day now and today's network
            // supply is known.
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
                    scratch.Utilisation[e] = utilisation;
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
                    scratch.Active[scratch.ActiveCount++] = e;

                    // 1. What a full day would use, per stock slot and network, and carried
                    //    output stock (written off above the cap).
                    Span<Fixed> need = scratch.Need.AsSpan(stockStart, slotCount);
                    Span<Fixed> upkeep = scratch.Upkeep.AsSpan(stockStart, slotCount);
                    need.Clear();
                    upkeep.Clear();
                    networkNeed.Clear();
                    Needs(state, e, utilisation, need, upkeep, carried, networkNeed);
                    for (int l = 0; l < lineCount; l++)
                    {
                        int row = s * lines + lineStart + l;
                        carried[l] = Fixed.Min(est.OutputStock[row], carried[l] * OutputStockDays);
                        if (scratch.CountUnits)
                            scratch.UnitsWrittenOff[data.Lines.Output[lineStart + l]] += est.OutputStock[row] - carried[l];
                        est.OutputStock[row] = carried[l];
                        scratch.Carried[row] = carried[l];
                    }

                    // 2. Input-limited share: the scarcest recipe input in stock (upkeep never limits).
                    Fixed inputShare = Fixed.One;
                    for (int k = 0; k < slotCount; k++)
                        if (need[k] > Fixed.Zero)
                            inputShare = Fixed.Min(inputShare, est.InputStock[stockStart + k] / need[k]);
                    scratch.InputShare[e] = inputShare;

                    // 3. Order what the networks would supply at that share.
                    for (int n = 0; n < networkCount; n++)
                    {
                        Fixed order = networkNeed[n] * inputShare;
                        scratch.NetworkOrder[e * networkCount + n] = order;
                        if (order != Fixed.Zero)
                            markets.Demand[Markets.RegionalMarket(state, s, networks.Product[n])] += order;
                    }

                    if (networks.BuildingMakes[b] != 0)
                        FinishDay(state, e, utilisation, inputShare);
                }
            }

            // Today's network supply, shared out by the allocation rules.
            Markets.AllocateNetworks(state);

            // Pass 2: everyone else runs at the smaller of its input-limited share and the share
            // of each network order it was granted, and draws (buys) only what it uses.
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int b = e % buildings;
                if (networks.BuildingMakes[b] != 0)
                {
                    // Producers ran in full; they buy no more than they were granted (they cover
                    // any rest from their own output, which only matters if a network can't
                    // supply even its own producers).
                    for (int n = 0; n < networkCount; n++)
                    {
                        int i = e * networkCount + n;
                        scratch.NetworkOrder[i] = Fixed.Min(scratch.NetworkOrder[i], scratch.NetworkGrant[i]);
                    }
                    continue;
                }
                Fixed utilisation = scratch.Utilisation[e];
                Fixed inputShare = scratch.InputShare[e];
                Fixed granted = Fixed.One;
                for (int n = 0; n < networkCount; n++)
                {
                    int i = e * networkCount + n;
                    Fixed order = scratch.NetworkOrder[i];
                    if (order != Fixed.Zero && scratch.NetworkGrant[i] < order)
                        granted = Fixed.Min(granted, scratch.NetworkGrant[i] / order);
                }
                Fixed share = inputShare * granted;
                if (granted != Fixed.One)
                {
                    for (int n = 0; n < networkCount; n++)
                    {
                        int i = e * networkCount + n;
                        scratch.NetworkOrder[i] = Fixed.Min(scratch.NetworkGrant[i], scratch.NetworkOrder[i] * granted);
                    }
                }
                FinishDay(state, e, utilisation, share);
            }
        }

        /// <summary>
        /// The rest of an establishment's day once its share is known: runs it, pays wages and
        /// posts non-market profit, uses input stock and orders it back toward target, and offers
        /// output. Reads the needs and carried stock pass 1 left in scratch.
        /// </summary>
        private static void FinishDay(SimState state, int e, Fixed utilisation, Fixed share)
        {
            var data = state.Data;
            var est = state.Establishments;
            var markets = state.Markets;
            var scratch = state.Scratch;
            var slots = data.StockSlots;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            int s = e / buildings, b = e - s * buildings;
            int lineStart = data.Buildings.LineStart[b];
            int lineCount = data.Buildings.LineCount[b];
            int slotCount = slots.BuildingCount[b];
            int stockStart = s * slots.TotalSlots + slots.BuildingStart[b];

            // Run: output into stock (goods, housing, networks) or sold at reference (services).
            Fixed profit = Run(state, e, utilisation, share, Span<Fixed>.Empty, viaMarkets: true) - PayWages(state, e);
            PayOwners(state, e, profit);

            // Use stock, then order to bring it back to target.
            for (int k = 0; k < slotCount; k++)
            {
                int row = stockStart + k;
                Fixed need = scratch.Need[row], upkeep = scratch.Upkeep[row];
                Fixed before = est.InputStock[row];
                Fixed used = need * share;
                used += Fixed.Min(before - used, upkeep); // unpaid upkeep is M4's wear
                est.InputStock[row] = before - used;
                if (scratch.CountUnits)
                    scratch.UnitsUsed[slots.SlotProduct[slots.BuildingStart[b] + k]] += used;
                Fixed daily = need + upkeep;
                Fixed order = Fixed.Max(Fixed.Zero, daily + (daily * InputStockDays - before) / StockAdjustmentDays);
                scratch.Order[row] = order;
                if (order != Fixed.Zero)
                    markets.Demand[Markets.RegionalMarket(state, s, slots.SlotProduct[slots.BuildingStart[b] + k])] += order;
            }

            // Offer today's output and a tenth of carried stock.
            for (int l = 0; l < lineCount; l++)
            {
                int row = s * lines + lineStart + l;
                Fixed carried = scratch.Carried[row];
                int m = Markets.OutputMarket(state, s, data.Lines.Output[lineStart + l]);
                Fixed offer = m < 0 ? Fixed.Zero : est.OutputStock[row] - carried + carried / StockAdjustmentDays;
                scratch.Offer[row] = offer;
                if (offer != Fixed.Zero)
                    markets.Supply[m] += offer;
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
        public static void Needs(SimState state, int e, Fixed utilisation, Span<Fixed> need, Span<Fixed> upkeep, Span<Fixed> capacity) =>
            Needs(state, e, utilisation, need, upkeep, capacity, Span<Fixed>.Empty);

        /// <summary>
        /// As above, and adds to <paramref name="networkNeed"/> (if not empty; indexed in
        /// <see cref="NetworkTable"/> order) a full day's draw of each network: recipe network
        /// inputs, electricity, and compute as automation rises. The same arithmetic as
        /// <see cref="Run"/> at an input share of 1.
        /// </summary>
        public static void Needs(SimState state, int e, Fixed utilisation, Span<Fixed> need, Span<Fixed> upkeep, Span<Fixed> capacity,
            Span<Fixed> networkNeed)
        {
            var networks = state.Data.Networks;
            bool withNetworks = networkNeed.Length > 0;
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
                        else if (withNetworks && networks.IndexOf[recipes.InputProduct[i]] >= 0)
                            networkNeed[networks.IndexOf[recipes.InputProduct[i]]] += scale * recipes.InputQty[i];
                    }
                    if (withNetworks)
                    {
                        Fixed levelsRun = installed * utilisation;
                        networkNeed[networks.IndexOf[recipes.ElectricityProduct]] +=
                            levelsRun * recipes.ElectricityAt0[g] * (Fixed.One + recipes.ElectricityAutomationRise[g] * a);
                        Fixed outValue = scale * recipes.OutputQty[g] * state.Data.Products.ReferencePrice[lines.Output[line]];
                        Fixed computeShare = lines.Path[line] == AutomationPath.Cognitive ? CognitiveComputeShare : PhysicalComputeShare;
                        networkNeed[networks.IndexOf[recipes.ComputeProduct]] +=
                            outValue * computeShare * a * recipes.ComputeMultiplier[g] / state.Data.Products.ReferencePrice[recipes.ComputeProduct];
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

        /// <summary>
        /// Pays the day's wages: <see cref="DailyWages"/> worked out per occupation, each added to
        /// <c>Scratch.WagesPaid</c> for its state and occupation, which Incomes pays to the pops.
        /// Returns the total, for the owners to pay.
        /// </summary>
        private static Fixed PayWages(SimState state, int e)
        {
            var est = state.Establishments;
            int stateId = e / state.Data.Buildings.Count;
            Fixed premium = Fixed.One + WagePremiumPerAugmentation * est.AutomationAugmentation[e];
            Fixed total = Fixed.Zero;
            for (int o = 0; o < DataCounts.Occupations; o++)
            {
                int staff = est.Staff[e * DataCounts.Occupations + o];
                if (staff == 0)
                    continue;
                int k = stateId * DataCounts.Occupations + o;
                Fixed paid = state.States.Wage[k] * staff * premium / SimCalendar.TicksPerYear;
                state.Scratch.WagesPaid[k] += paid;
                total += paid;
            }
            return total;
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
        /// regional market price, networks at the regional market price, services at the state's
        /// service price), and gives its output quantity and that output's value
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
                Fixed delivered = data.Products.Kind[output] == ProductKind.Service ? outQty + outQty * ComputeSupport * a : outQty;
                outputQty += delivered;
                outputValueAtReference += delivered == outQty ? outValue : delivered * prices[output];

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
        /// regional market price, services at the state's service price.
        /// </summary>
        private static Fixed TodaysValue(SimState state, int stateId, int building, int product, Fixed qty)
        {
            var products = state.Data.Products;
            if (products.Kind[product] == ProductKind.Network)
                return Fixed.MulDiv(qty, state.Markets.Price[Markets.RegionalMarket(state, stateId, product)], products.Batch[product]);
            if (products.Kind[product] == ProductKind.Service)
                return Fixed.MulDiv(qty, state.Services.Price[stateId * state.Data.ServiceCount + product - state.Data.FirstService], products.Batch[product]);
            if (!StockSlotTable.IsStockable(products, product))
                return qty * products.ReferencePrice[product];
            var slots = state.Data.StockSlots;
            int m = Markets.RegionalMarket(state, stateId, product);
            int start = slots.BuildingStart[building];
            for (int k = start; k < start + slots.BuildingCount[building]; k++)
                if (slots.SlotProduct[k] == product)
                    return Fixed.MulDiv(qty, Contracts.BlendedPrice(state, stateId * slots.TotalSlots + k, m, product), products.Batch[product]);
            return Fixed.MulDiv(qty, Markets.PriceFacedBy(state, state.States.Owner[stateId], m), products.Batch[product]);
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
            Run(state, e, utilisation, Fixed.One, flows, viaMarkets: false);

        /// <summary>
        /// One day of output at <paramref name="utilisation"/> × <paramref name="inputShare"/>.
        /// With <paramref name="viaMarkets"/>, goods, housing and network output goes into output
        /// stock and stockable inputs, upkeep and robots are left out of the value (bought in
        /// markets and drawn from stock by the caller) and so are network draws (bought in their
        /// markets, ordered from <see cref="Needs"/>); service output and inputs are recorded
        /// for <see cref="Services"/> to settle. Without it, nothing changes and everything is
        /// valued at reference price.
        /// </summary>
        private static Fixed Run(SimState state, int e, Fixed utilisation, Fixed inputShare, Span<Fixed> flows, bool viaMarkets)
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
                bool service = products.Kind[output] == ProductKind.Service;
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
                    if (service)
                    {
                        // Services: compute support raises capacity by up to 10% (spec 4.2), in
                        // proportion to compute bought ÷ compute at full automation, which is a.
                        outQty += outQty * ComputeSupport * a;
                        if (viaMarkets)
                        {
                            state.Scratch.ServiceOutput[row] += outQty;
                            state.Scratch.ServiceAutomation[row] += outQty * a;
                        }
                        else
                            value += outQty * prices[output];
                    }
                    else if (outputToStock)
                    {
                        est.OutputStock[row] += outQty;
                        if (state.Scratch.CountUnits)
                            state.Scratch.UnitsMade[output] += outQty;
                    }
                    else
                        value += outValue;
                    if (record) flows[output] += outQty;

                    // Inputs.
                    int inEnd = recipes.InputStart[g] + recipes.InputCount[g];
                    for (int i = recipes.InputStart[g]; i < inEnd; i++)
                    {
                        int product = recipes.InputProduct[i];
                        Fixed qty = scale * recipes.InputQty[i];
                        if (!viaMarkets)
                            value -= qty * prices[product];
                        else if (products.Kind[product] == ProductKind.Service)
                            state.Scratch.ServiceOrder[e * data.ServiceCount + product - data.FirstService] += qty;
                        if (record) flows[product] -= qty;
                    }

                    // Electricity: draw × (1 + rise × a), on capacity run.
                    Fixed power = levelsRun * recipes.ElectricityAt0[g] * (Fixed.One + recipes.ElectricityAutomationRise[g] * a);
                    if (!viaMarkets)
                        value -= power * prices[electricity];
                    if (record) flows[electricity] -= power;

                    // Compute: a share of output value, bought at reference price.
                    Fixed computeCost = outValue * computeShare * a * recipes.ComputeMultiplier[g];
                    if (!viaMarkets)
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
