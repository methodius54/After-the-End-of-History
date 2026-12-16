using System;
using Sim.Core.Data;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Monthly, per corporation (staggered by corporation id): markup pricing (Phase 1 spec 9.3).
    /// Each corporation sets an asking price for each markup-priced good it makes, in each region
    /// it sells in, written to every one of its line rows there (<c>Establishments.Price</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// P* = c (1 + μ), μ = μ_sector + 0.5 HHI + 0.1 (u − 0.85) ÷ 0.15 − 0.1 (inventory days − 30) ÷ 30
    /// + 0.1 × intangible intensity. The price moves toward P* by at most 2% a month and stays
    /// within 0.2–5× reference.
    /// </para>
    /// <para>
    /// A producer subsidy at rate r (paid on sale value, <c>Markets</c> settlement) is partly
    /// passed on (SPEC-025): P* ÷ (1 + θ r), with pass-through θ = 1 − 0.5 HHI, all of it in a
    /// competitive market and half for a monopolist.
    /// </para>
    /// <para>
    /// HHI (SPEC-019) is each regional market's concentration, measured daily by
    /// <see cref="MeasureConcentration"/>: every domestic sector corporation counts as its
    /// building's <c>EquivalentFirms</c> N equal firms, adding share² ÷ N. Shares are capacity
    /// (line capital) shares rather than sales, so they are stable and exist before the first
    /// sale; a major alone in its region gets HHI = 1/N.
    /// </para>
    /// <para>
    /// c, the unit cost, is the corporation's daily cost of making the good in the region
    /// (inputs at today's regional prices, wages shared across a building's lines by output value
    /// at reference, and WACC × capital) ÷ its daily output, at the utilisation its staff allow.
    /// u is that utilisation, weighted by output; inventory days are output stock ÷ daily output.
    /// </para>
    /// <para>
    /// STOPGAP(SG-017): terms that wait for later systems. Intangible intensity is 0 (M4); expected inflation never
    /// exceeds 4% a year, so the 2% monthly limit always applies (M6); a seller priced above the
    /// regional average doesn't lose buyers (M4, when named corporations compete); the unit cost
    /// is today's, not last month's average.
    /// </para>
    /// <para>No allocation: per-call buffers are on the stack.</para>
    /// </remarks>
    public static class Pricing
    {
        /// <summary>STOPGAP(SG-016): the cost of capital, until interest rates and equity yields exist (M4).</summary>
        public static readonly Fixed Wacc = Fixed.FromRatio(8, 100);
        private static readonly Fixed MaxMonthlyMove = Fixed.FromRatio(2, 100);
        private static readonly Fixed TermWeight = Fixed.FromRatio(1, 10);
        private static readonly Fixed NormalUtilisation = Fixed.FromRatio(85, 100);
        private static readonly Fixed UtilisationRange = Fixed.FromRatio(15, 100);
        private static readonly Fixed NormalInventoryDays = Fixed.FromInt(30);
        private static readonly Fixed Half = Fixed.FromRatio(1, 2);

        /// <summary>
        /// Daily, before the corporations price (and by the test world generator before its
        /// pricing rounds): each markup good's regional HHI (SPEC-019) into
        /// <c>Scratch.MarketHhi</c>, from capacity shares. No allocation.
        /// </summary>
        public static void MeasureConcentration(SimState state)
        {
            var data = state.Data;
            var scratch = state.Scratch;
            var products = data.Products;
            int lines = data.Lines.Count, nations = state.NationCount, productCount = products.Count;
            Fixed[] capacity = scratch.ConcentrationCapacity, hhi = scratch.MarketHhi;
            Array.Clear(capacity, 0, capacity.Length);
            for (int row = 0; row < state.Establishments.LineRowCount; row++)
            {
                int s = row / lines, line = row - s * lines;
                if (products.Pricing[data.Lines.Output[line]] != PricingRegime.Markup)
                    continue;
                Fixed k = LineCapital(state, row);
                if (k != Fixed.Zero)
                    capacity[(state.States.Region[s] * nations + state.States.Owner[s]) * lines + line] += k;
            }
            // Totals per market (kept in the HHI buffer), then each corporation's share² ÷ N.
            Array.Clear(hhi, 0, hhi.Length);
            for (int i = 0; i < capacity.Length; i++)
                if (capacity[i] != Fixed.Zero)
                    hhi[i / (nations * lines) * productCount + data.Lines.Output[i % lines]] += capacity[i];
            Span<Fixed> total = stackalloc Fixed[productCount];
            int regions = state.Regions.Count;
            for (int r = 0; r < regions; r++)
            {
                for (int p = 0; p < productCount; p++)
                {
                    total[p] = hhi[r * productCount + p];
                    hhi[r * productCount + p] = Fixed.Zero;
                }
                for (int i = r * nations * lines; i < (r + 1) * nations * lines; i++)
                {
                    Fixed k = capacity[i];
                    if (k == Fixed.Zero)
                        continue;
                    int line = i % lines;
                    int p = data.Lines.Output[line];
                    Fixed share = k / total[p];
                    hhi[r * productCount + p] += share * share / data.Buildings.EquivalentFirms[data.Lines.Building[line]];
                }
            }
        }

        /// <summary>The monthly job for one corporation.</summary>
        public static void MonthlyCorporation(SimState state, int corporation) =>
            SetCorporationPrices(state, corporation, capped: true);

        /// <summary>
        /// Sets the corporation's asking prices. With <paramref name="capped"/>, each moves toward
        /// its target by at most 2% (the monthly rule); without, it jumps to the target (used by
        /// the test world generator to start at the markup equilibrium).
        /// </summary>
        public static void SetCorporationPrices(SimState state, int corporation, bool capped)
        {
            var data = state.Data;
            var est = state.Establishments;
            var products = data.Products;
            int buildings = data.Buildings.Count;
            int lineTotal = data.Lines.Count;
            int regions = state.Regions.Count;
            // Domestic sector corporations (D5): id = nation × building-type count + building type,
            // owning that nation's establishments of that type. Named corporations (M4) will need
            // their own list of establishments.
            int building = corporation % buildings;
            int nation = corporation / buildings;
            int lineStart = data.Buildings.LineStart[building];
            int lineCount = data.Buildings.LineCount[building];

            bool any = false;
            for (int k = 0; k < lineCount; k++)
                any |= products.Pricing[data.Lines.Output[lineStart + k]] == PricingRegime.Markup;
            if (!any)
                return;

            // Per line of the building and region: cost, output, utilisation × output, stock.
            int cells = lineCount * regions;
            Span<Fixed> cost = stackalloc Fixed[cells];
            Span<Fixed> qty = stackalloc Fixed[cells];
            Span<Fixed> usedQty = stackalloc Fixed[cells];
            Span<Fixed> stock = stackalloc Fixed[cells];
            Span<Fixed> lineCost = stackalloc Fixed[lineCount];
            Span<Fixed> lineQty = stackalloc Fixed[lineCount];
            Span<Fixed> lineValue = stackalloc Fixed[lineCount];
            cost.Clear(); qty.Clear(); usedQty.Clear(); stock.Clear();

            for (int s = 0; s < state.States.Count; s++)
            {
                if (state.States.Owner[s] != nation)
                    continue;
                int e = s * buildings + building;
                if (!Owns(state, e, corporation))
                    continue;
                Fixed utilisation = Production.Utilisation(state, e);
                if (utilisation <= Fixed.Zero)
                    continue;

                Fixed totalValue = Fixed.Zero;
                for (int k = 0; k < lineCount; k++)
                {
                    int line = lineStart + k;
                    lineCost[k] = Production.LineCost(state, e, line, utilisation, out lineQty[k], out lineValue[k])
                                  + Wacc * LineCapital(state, s * lineTotal + line) / SimCalendar.TicksPerYear;
                    totalValue += lineValue[k];
                }
                if (totalValue == Fixed.Zero)
                    continue;
                Fixed wages = Production.DailyWages(state, e);
                int region = state.States.Region[s];
                for (int k = 0; k < lineCount; k++)
                {
                    int line = lineStart + k;
                    if (lineQty[k] == Fixed.Zero || products.Pricing[data.Lines.Output[line]] != PricingRegime.Markup)
                        continue;
                    int i = k * regions + region;
                    cost[i] += lineCost[k] + Fixed.MulDiv(wages, lineValue[k], totalValue);
                    qty[i] += lineQty[k];
                    usedQty[i] += utilisation * lineQty[k];
                    stock[i] += est.OutputStock[s * lineTotal + line];
                }
            }

            // Targets per line and region, then every one of the corporation's rows there.
            Span<Fixed> target = stackalloc Fixed[cells];
            target.Clear();
            for (int k = 0; k < lineCount; k++)
            {
                int product = data.Lines.Output[lineStart + k];
                Fixed subsidy = state.Nations.SubsidyRate[Stores.NationStore.SubsidyIndex(nation, product, products.Count, Stores.SubsidyKind.Producer)];
                for (int r = 0; r < regions; r++)
                {
                    int i = k * regions + r;
                    if (qty[i] != Fixed.Zero)
                        target[i] = TargetPrice(products.Markup[product], cost[i], qty[i], usedQty[i] / qty[i], stock[i] / qty[i], products.Batch[product],
                            subsidy, state.Scratch.MarketHhi[r * products.Count + product]);
                }
            }
            for (int s = 0; s < state.States.Count; s++)
            {
                if (state.States.Owner[s] != nation)
                    continue;
                int e = s * buildings + building;
                if (!Owns(state, e, corporation))
                    continue;
                int region = state.States.Region[s];
                for (int k = 0; k < lineCount; k++)
                {
                    int line = lineStart + k;
                    int product = data.Lines.Output[line];
                    int i = k * regions + region;
                    if (qty[i] == Fixed.Zero)
                        continue; // nothing made in the region this month: the price holds
                    Fixed goal = target[i];
                    int row = s * lineTotal + line;
                    Fixed reference = products.ReferencePrice[product] * products.Batch[product];
                    Fixed next = capped ? MoveToward(est.Price[row], goal, MaxMonthlyMove) : goal;
                    est.Price[row] = Fixed.Clamp(next, reference / 5, reference * 5);
                }
            }
        }

        /// <summary>
        /// P* per batch = unit cost × batch × (1 + μ) (spec 9.3), with μ from the sector markup,
        /// 0.5 × <paramref name="hhi"/>, utilisation and inventory days (the intangible term is 0
        /// for now, STOPGAP(SG-017)); a producer subsidy at rate <paramref name="producerSubsidy"/>
        /// is passed on as P* ÷ (1 + θ r), θ = 1 − 0.5 HHI (SPEC-025). Can be zero or negative when stock is far above 30 days; the caller clamps
        /// to the price bounds.
        /// </summary>
        public static Fixed TargetPrice(Fixed sectorMarkup, Fixed dailyCost, Fixed dailyQty, Fixed utilisation, Fixed inventoryDays, Fixed batch,
            Fixed producerSubsidy, Fixed hhi)
        {
            Fixed mu = sectorMarkup
                       + Half * hhi
                       + TermWeight * (utilisation - NormalUtilisation) / UtilisationRange
                       - TermWeight * (inventoryDays - NormalInventoryDays) / NormalInventoryDays;
            Fixed price = Fixed.MulDiv(dailyCost, batch, dailyQty) * (Fixed.One + mu);
            if (producerSubsidy == Fixed.Zero)
                return price;
            return price / (Fixed.One + PassThrough(hhi) * producerSubsidy);
        }

        /// <summary>The share of a producer subsidy passed on in the price: θ = 1 − 0.5 HHI (SPEC-025).</summary>
        public static Fixed PassThrough(Fixed hhi) => Fixed.One - Half * hhi;

        /// <summary>Moves <paramref name="price"/> toward <paramref name="goal"/> by at most <paramref name="maxShare"/> of itself.</summary>
        public static Fixed MoveToward(Fixed price, Fixed goal, Fixed maxShare)
        {
            Fixed step = price * maxShare;
            return goal > price ? Fixed.Min(goal, price + step) : Fixed.Max(goal, price - step);
        }

        private static bool Owns(SimState state, int e, int corporation)
        {
            var est = state.Establishments;
            for (int k = e * Stores.EstablishmentStore.MaxOwners; k < (e + 1) * Stores.EstablishmentStore.MaxOwners; k++)
                if (est.Owner[k] == corporation && est.OwnerShare[k] > Fixed.Zero)
                    return true;
            return false;
        }

        public static Fixed LineCapital(SimState state, int row)
        {
            Fixed total = Fixed.Zero;
            for (int g = 0; g < DataCounts.GenerationsPerLine; g++)
                total += state.Establishments.Capital[row * DataCounts.GenerationsPerLine + g];
            return total;
        }
    }
}
