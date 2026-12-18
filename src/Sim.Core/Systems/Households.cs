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
    /// Housing cost first and debt service (7.2's steps 1 and 2) wait for M3.3 and M4–M5.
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
        /// units a year, all of them together). Adds the quantities bought to
        /// <paramref name="quantity"/> (one entry per product, units a year) at
        /// <paramref name="unitPrice"/> (money units a unit, one per product). Allocates nothing.
        /// </summary>
        public static HouseholdBudget Spend(StaticData data, long people, Fixed income, Fixed tax,
            Fixed savingRate, Fixed needsMultiplier, ReadOnlySpan<Fixed> unitPrice, Span<Fixed> quantity)
        {
            var budget = new HouseholdBudget();
            if (people <= 0)
                return budget;
            var products = data.Products;
            var needs = data.Needs;
            int retail = data.RetailProduct;
            Fixed heads = Fixed.FromInt(people) * needsMultiplier;

            // The needs basket's cost, margin included.
            Fixed cost = Fixed.Zero;
            for (int i = 0; i < needs.Count; i++)
            {
                int p = needs.Product[i];
                Fixed value = needs.QtyPerPersonYear[i] * heads * unitPrice[p];
                cost += value;
                if (CarriesMargin(products, p))
                    cost += value * RetailMargin;
            }
            budget.NeedsCost = cost;
            budget.NeedsMet = cost <= income || cost == Fixed.Zero ? Fixed.One : income / cost;

            Fixed margin = Fixed.Zero;
            for (int i = 0; i < needs.Count; i++)
            {
                int p = needs.Product[i];
                Fixed qty = needs.QtyPerPersonYear[i] * heads * budget.NeedsMet;
                quantity[p] += qty;
                if (CarriesMargin(products, p))
                    margin += qty * unitPrice[p] * RetailMargin;
            }

            Fixed after = income - cost - tax;
            if (after > Fixed.Zero)
            {
                budget.Saving = after * savingRate;
                budget.AboveNeeds = after - budget.Saving;
                Fixed perHead = income / Fixed.FromInt(people);
                var table = data.Budget;
                Fixed onePlusMargin = Fixed.One + RetailMargin;
                for (int c = 0; c < table.Count; c++)
                {
                    Fixed spend = BandSpend(table, c, perHead, budget.AboveNeeds);
                    for (int k = table.ProductStart[c]; k < table.ProductStart[c] + table.ProductCount[c]; k++)
                    {
                        int p = table.Product[k];
                        Fixed value = spend * table.Split[k];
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
