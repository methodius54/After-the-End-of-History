using System;
using Sim.Core.Data;

namespace Sim.Core.Systems
{
    /// <summary>What a group of people spends their income on in a year, by <see cref="Households.Spend"/>.</summary>
    public struct HouseholdBudget
    {
        /// <summary>The needs basket's full cost, margin included.</summary>
        public Fixed NeedsCost;
        /// <summary>Share of the needs basket bought, 0 to 1.</summary>
        public Fixed NeedsMet;
        public Fixed Saving;
        /// <summary>Spending above needs, by the budget shares.</summary>
        public Fixed AboveNeeds;
    }

    /// <summary>
    /// Household spending (Phase 1 spec 7.2), as a pure function so the test world's calibration
    /// and the pops' spending use the same rule. In the spec's order: the needs basket
    /// (Appendix E, × the occupation's multiplier), bought in proportion if income falls short;
    /// then taxes; then saving, a rate on income after needs; then the rest by the marginal budget
    /// shares for the income per head, interpolated between band anchors. Every good carries the
    /// 35% retail and logistics margin, bought as retail services; housing, networks and services
    /// carry none. Within a budget category the margin comes out of the category's spending.
    /// Housing is bought like any other product (its market price is the rent); debt service
    /// (7.2's step 2) waits for M4–M5.
    /// </summary>
    public static class Households
    {
        /// <summary>Retail and logistics margin on goods (spec 7.2).</summary>
        public static readonly Fixed RetailMargin = Fixed.FromRatio(35, 100);

        /// <summary>
        /// Income per head a year (money units, $1,000) at which each band's shares hold exactly:
        /// the middle of the under-$10k, $10–30k and $30–80k bands, and $110k for the open top
        /// band. Linear between, flat beyond the ends.
        /// </summary>
        public static readonly Fixed[] BandAnchors = { Fixed.FromInt(5), Fixed.FromInt(20), Fixed.FromInt(55), Fixed.FromInt(110) };

        /// <summary>SPEC-035: a price factor is held to this range of the base share or split.</summary>
        public static readonly Fixed MinPriceFactor = Fixed.FromRatio(1, 2), MaxPriceFactor = Fixed.FromInt(2);

        /// <summary>
        /// SPEC-035's price response for one set of prices (one per product, money units a unit),
        /// to pass to <see cref="Spend(StaticData, long, Fixed, Fixed, Fixed, Fixed, ReadOnlySpan{Fixed}, ReadOnlySpan{Fixed}, Fixed, ReadOnlySpan{Fixed}, ReadOnlySpan{Fixed}, Span{Fixed})"/>.
        /// Per category, <paramref name="categoryFactor"/> = 1 + (1 − ε)(P − 1), held to 0.5–2,
        /// where P is the category's price ÷ reference weighted by its base splits; the budget
        /// shares are scaled by these factors and renormalised in <c>Spend</c>. Per budget product
        /// row, <paramref name="split"/> is the base split scaled the same way by its own price ÷
        /// reference with the category's substitution elasticity σ, renormalised so each
        /// category's splits sum to exactly 1. At reference prices every factor is 1 and every
        /// split its base, exactly. Prices are the full price (public provision is handled by
        /// <c>Spend</c>'s pay shares, not here). Allocates nothing.
        /// </summary>
        public static void PriceFactors(StaticData data, ReadOnlySpan<Fixed> unitPrice, Span<Fixed> categoryFactor, Span<Fixed> split)
        {
            var table = data.Budget;
            var reference = data.Products.ReferencePrice;
            for (int c = 0; c < table.Count; c++)
            {
                int first = table.ProductStart[c], end = first + table.ProductCount[c];
                Fixed price = Fixed.Zero, weighted = Fixed.Zero;
                bool moved = false;
                for (int k = first; k < end; k++)
                {
                    int p = table.Product[k];
                    Fixed ratio = unitPrice[p] == reference[p] ? Fixed.One : unitPrice[p] / reference[p];
                    price += table.Split[k] * ratio;
                    Fixed factor = Factor(table.Substitution[c], ratio);
                    moved |= factor != Fixed.One;
                    split[k] = table.Split[k] * factor;
                    weighted += split[k];
                }
                categoryFactor[c] = Factor(table.PriceElasticity[c], price);
                if (!moved)
                {
                    for (int k = first; k < end; k++)
                        split[k] = table.Split[k];
                    continue;
                }
                Fixed soFar = Fixed.Zero;
                for (int k = first; k < end - 1; k++)
                {
                    split[k] = split[k] / weighted;
                    soFar += split[k];
                }
                split[end - 1] = Fixed.One - soFar;
            }
        }

        /// <summary>1 + (1 − elasticity)(ratio − 1), held to <see cref="MinPriceFactor"/>–<see cref="MaxPriceFactor"/>.</summary>
        private static Fixed Factor(Fixed elasticity, Fixed ratio)
        {
            if (ratio == Fixed.One || elasticity == Fixed.One)
                return Fixed.One;
            Fixed factor = Fixed.One + (Fixed.One - elasticity) * (ratio - Fixed.One);
            return Fixed.Min(MaxPriceFactor, Fixed.Max(MinPriceFactor, factor));
        }

        /// <summary>Whether a product carries the retail margin: goods other than housing.</summary>
        public static bool CarriesMargin(ProductTable products, int p) =>
            products.Kind[p] == ProductKind.Good && products.Tier[p] != GoodTier.Housing;

        /// <summary>A budget category's share of spending above needs at this income per head.</summary>
        public static Fixed BandShare(BudgetTable budget, int category, Fixed incomePerHead) =>
            BandSpend(budget, category, incomePerHead, Fixed.One);

        /// <summary>
        /// <paramref name="amount"/> × the category's share at this income per head, without
        /// rounding the share first (a share has only 4 decimals; spending can be large).
        /// </summary>
        public static Fixed BandSpend(BudgetTable budget, int category, Fixed incomePerHead, Fixed amount)
        {
            int row = category * BudgetTable.Bands;
            if (incomePerHead <= BandAnchors[0])
                return amount * budget.Share[row];
            for (int b = 1; b < BudgetTable.Bands; b++)
            {
                if (incomePerHead > BandAnchors[b])
                    continue;
                Fixed low = budget.Share[row + b - 1], high = budget.Share[row + b];
                return amount * low + Fixed.MulDiv(amount * (high - low), incomePerHead - BandAnchors[b - 1], BandAnchors[b] - BandAnchors[b - 1]);
            }
            return amount * budget.Share[row + BudgetTable.Bands - 1];
        }

        /// <summary>
        /// A year's spending for <paramref name="people"/> people with <paramref name="income"/> (money
        /// units a year, all of them together), paying the full price of everything and with no
        /// wealth effect. See the full overload.
        /// </summary>
        public static HouseholdBudget Spend(StaticData data, long people, Fixed income, Fixed tax,
            Fixed savingRate, Fixed needsMultiplier, ReadOnlySpan<Fixed> unitPrice, Span<Fixed> quantity) =>
            Spend(data, people, income, tax, savingRate, needsMultiplier, unitPrice, ReadOnlySpan<Fixed>.Empty, Fixed.Zero, quantity);

        /// <summary>
        /// A year's spending for <paramref name="people"/> people with <paramref name="income"/> (money
        /// units a year, all of them together). Adds the quantities used to
        /// <paramref name="quantity"/> (one entry per product, units a year) at
        /// <paramref name="unitPrice"/> (money units a unit, one per product). Allocates nothing.
        /// <para>
        /// <paramref name="payShare"/> (one per product, or empty for all 1) is the share of a
        /// product's price the people pay themselves: below 1 for services under public
        /// provision (spec 7.7). They use the needs basket and their budget shares' worth of it
        /// but pay only that share, and the money the state's share frees is spent across the
        /// categories by the same shares (renormalised), so "a high public share frees pop income".
        /// </para>
        /// <para>
        /// <paramref name="wealthSpending"/> (money units a year) is spec 7.4's wealth effect: it
        /// pays for needs if income falls short, then adds to spending above needs, and is never
        /// saved.
        /// </para>
        /// </summary>
        public static HouseholdBudget Spend(StaticData data, long people, Fixed income, Fixed tax,
            Fixed savingRate, Fixed needsMultiplier, ReadOnlySpan<Fixed> unitPrice, ReadOnlySpan<Fixed> payShare,
            Fixed wealthSpending, Span<Fixed> quantity) =>
            Spend(data, people, income, tax, savingRate, needsMultiplier, unitPrice, payShare, wealthSpending,
                ReadOnlySpan<Fixed>.Empty, ReadOnlySpan<Fixed>.Empty, quantity);

        /// <summary>
        /// As the overload above, with SPEC-035's price response: <paramref name="categoryFactor"/>
        /// (one per budget category) and <paramref name="split"/> (one per budget product row), from
        /// <see cref="PriceFactors"/> at the same prices, or both empty for the base shares and
        /// splits. Each category's share above needs is its base share × its factor, renormalised
        /// so the shares sum to 1 (a dear necessity squeezes the rest); the needs basket isn't
        /// affected.
        /// </summary>
        public static HouseholdBudget Spend(StaticData data, long people, Fixed income, Fixed tax,
            Fixed savingRate, Fixed needsMultiplier, ReadOnlySpan<Fixed> unitPrice, ReadOnlySpan<Fixed> payShare,
            Fixed wealthSpending, ReadOnlySpan<Fixed> categoryFactor, ReadOnlySpan<Fixed> split, Span<Fixed> quantity)
        {
            var budget = new HouseholdBudget();
            if (people <= 0)
                return budget;
            var products = data.Products;
            var needs = data.Needs;
            int retail = data.RetailProduct;
            bool allPaid = payShare.IsEmpty;
            Fixed heads = Fixed.FromInt(people) * needsMultiplier;
            Fixed available = income + wealthSpending;

            // The needs basket's cost to the people, margin included.
            Fixed cost = Fixed.Zero;
            for (int i = 0; i < needs.Count; i++)
            {
                int p = needs.Product[i];
                Fixed value = needs.QtyPerPersonYear[i] * heads * unitPrice[p];
                if (!allPaid)
                    value *= payShare[p];
                cost += value;
                if (CarriesMargin(products, p))
                    cost += value * RetailMargin;
            }
            budget.NeedsCost = cost;
            budget.NeedsMet = cost <= available || cost == Fixed.Zero ? Fixed.One : available / cost;

            Fixed margin = Fixed.Zero;
            for (int i = 0; i < needs.Count; i++)
            {
                int p = needs.Product[i];
                Fixed qty = needs.QtyPerPersonYear[i] * heads * budget.NeedsMet;
                quantity[p] += qty;
                if (CarriesMargin(products, p))
                    margin += qty * unitPrice[p] * RetailMargin;
            }

            Fixed after = available - cost - tax;
            if (after > Fixed.Zero)
            {
                Fixed fromIncome = income - cost - tax;
                budget.Saving = fromIncome > Fixed.Zero ? fromIncome * savingRate : Fixed.Zero;
                budget.AboveNeeds = after - budget.Saving;
                Fixed perHead = income / Fixed.FromInt(people);
                var table = data.Budget;
                Fixed onePlusMargin = Fixed.One + RetailMargin;
                ReadOnlySpan<Fixed> splits = split.IsEmpty ? table.Split : split;
                bool weighted = !categoryFactor.IsEmpty;

                // Category c gets its base share × its price factor (SPEC-035) × A, where A makes what
                // the people pay add up to their spending above needs:
                // A = above needs ÷ Σ share × factor × (the share of its splits they pay). That both
                // renormalises the factors and scales for public provision, with one division a pop;
                // when everything is paid and no factor moved, A is exactly the spending above needs.
                bool moved = false;
                if (weighted)
                    for (int c = 0; c < table.Count && !moved; c++)
                        moved = categoryFactor[c] != Fixed.One;
                Fixed amount = budget.AboveNeeds;
                if (!allPaid || moved)
                {
                    Fixed paid = Fixed.Zero;
                    for (int c = 0; c < table.Count; c++)
                    {
                        Fixed share = BandSpend(table, c, perHead, moved ? categoryFactor[c] : Fixed.One);
                        if (allPaid)
                        {
                            paid += share; // splits sum to 1
                            continue;
                        }
                        for (int k = table.ProductStart[c]; k < table.ProductStart[c] + table.ProductCount[c]; k++)
                            paid += share * splits[k] * payShare[table.Product[k]];
                    }
                    if (paid > Fixed.Zero)
                        amount = budget.AboveNeeds / paid;
                }
                for (int c = 0; c < table.Count; c++)
                {
                    Fixed spend = BandSpend(table, c, perHead, moved ? amount * categoryFactor[c] : amount);
                    for (int k = table.ProductStart[c]; k < table.ProductStart[c] + table.ProductCount[c]; k++)
                    {
                        int p = table.Product[k];
                        Fixed value = spend * splits[k];
                        if (CarriesMargin(products, p))
                        {
                            Fixed goods = value / onePlusMargin;
                            margin += value - goods;
                            value = goods;
                        }
                        quantity[p] += value / unitPrice[p];
                    }
                }
            }
            quantity[retail] += margin / unitPrice[retail];
            return budget;
        }
    }
}
