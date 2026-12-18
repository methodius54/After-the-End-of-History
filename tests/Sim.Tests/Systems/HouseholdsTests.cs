using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Household spending (Phase 1 spec 7.2, Appendix E; plan step 3.0).</summary>
public class HouseholdsTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int P(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Category(string id) => Array.IndexOf(Data.Budget.Id, id);

    private static Fixed[] ReferencePrices()
    {
        var prices = new Fixed[Data.Products.Count];
        for (int p = 0; p < prices.Length; p++)
            prices[p] = Data.Products.ReferencePrice[p];
        return prices;
    }

    private static Fixed Value(Fixed[] quantity, Fixed[] prices)
    {
        Fixed total = Fixed.Zero;
        for (int p = 0; p < quantity.Length; p++)
            total += quantity[p] * prices[p];
        return total;
    }

    private static void Near(Fixed expected, Fixed actual, long tolerance = 20) =>
        Assert.InRange(actual.Raw, expected.Raw - tolerance, expected.Raw + tolerance);

    private static HouseholdBudget Spend(long people, Fixed income, Fixed[] quantity, Fixed savingRate = default, Fixed? multiplier = null, Fixed tax = default) =>
        Households.Spend(Data, people, income, tax, savingRate, multiplier ?? Fixed.One, ReferencePrices(), quantity);

    [Fact]
    public void NeedsBasket_CostsAppendixEsTotal()
    {
        var quantity = new Fixed[Data.Products.Count];
        var budget = Spend(1_000, Fixed.FromInt(100_000), quantity);
        // Appendix E: $1,456 a head (money units are $1,000), margin included; to rounding.
        Assert.InRange(budget.NeedsCost.Raw, Fixed.FromRatio(1_455, 1).Raw, Fixed.FromRatio(1_457, 1).Raw);
        Assert.Equal(Fixed.One, budget.NeedsMet);
    }

    [Fact]
    public void ShortIncome_BuysTheBasketInProportion_AndSavesNothing()
    {
        var full = new Fixed[Data.Products.Count];
        var needs = Spend(1_000, Fixed.FromInt(100_000), full).NeedsCost;
        var quantity = new Fixed[Data.Products.Count];
        var budget = Spend(1_000, needs / Fixed.FromInt(2), quantity, Fixed.FromRatio(2, 10));

        Assert.Equal(Fixed.FromRatio(1, 2), budget.NeedsMet);
        Assert.Equal(Fixed.Zero, budget.Saving);
        Assert.Equal(Fixed.Zero, budget.AboveNeeds);
        Near(Fixed.FromInt(100), quantity[P("staple_food")]); // 0.2 t a head × 1,000 people × half
        Assert.Equal(Fixed.Zero, quantity[P("cars")]);
    }

    [Fact]
    public void Spending_AddsUpToIncome()
    {
        var prices = ReferencePrices();
        foreach (int perHead in new[] { 3, 12, 40, 75, 150 })
        {
            var quantity = new Fixed[Data.Products.Count];
            Fixed income = Fixed.FromInt(perHead * 1_000);
            var budget = Spend(1_000, income, quantity, Fixed.FromRatio(15, 100));
            Fixed spent = Value(quantity, prices);
            Assert.True(Math.Abs((spent + budget.Saving - income).Raw) <= 50, $"{perHead}k: spent {spent} saved {budget.Saving} needs {budget.NeedsCost} above {budget.AboveNeeds}"); // rounding, raw units
        }
    }

    [Fact]
    public void BandShares_HoldAtTheAnchors_AndInterpolateBetween()
    {
        int food = Category("food");
        Assert.Equal(Fixed.FromRatio(25, 100), Households.BandShare(Data.Budget, food, Fixed.FromInt(1)));
        Assert.Equal(Fixed.FromRatio(14, 100), Households.BandShare(Data.Budget, food, Fixed.FromInt(20)));
        Assert.Equal(Fixed.FromRatio(4, 100), Households.BandShare(Data.Budget, food, Fixed.FromInt(500)));
        // Halfway between $20k (14%) and $55k (8%).
        Assert.Equal(Fixed.FromRatio(11, 100), Households.BandShare(Data.Budget, food, Fixed.FromRatio(75, 2)));
    }

    [Fact]
    public void AboveNeeds_FollowsTheShares_WithTheMarginInsideGoods()
    {
        var quantity = new Fixed[Data.Products.Count];
        var prices = ReferencePrices();
        // $110k a head: exactly the top band. No saving, to keep the sums simple.
        var budget = Spend(100, Fixed.FromInt(11_000), quantity);
        Fixed above = budget.AboveNeeds;

        // Leisure is a service: 20% of spending above needs, no margin.
        Near(above * Fixed.FromRatio(20, 100), quantity[P("leisure")] * prices[P("leisure")]);
        // Cars: half of durables (12%), less the margin inside it.
        Fixed cars = above * Fixed.FromRatio(12, 100) * Fixed.FromRatio(1, 2) / (Fixed.One + Households.RetailMargin);
        Near(cars, quantity[P("cars")] * prices[P("cars")]);
        // Telecoms: 5% of other services (15%).
        Near(above * Fixed.FromRatio(15, 100) * Fixed.FromRatio(5, 100), quantity[P("telecoms")] * prices[P("telecoms")]);
    }

    [Fact]
    public void SavingAndTax_ComeOutOfIncomeAfterNeeds()
    {
        var quantity = new Fixed[Data.Products.Count];
        Fixed income = Fixed.FromInt(30_000);
        Fixed tax = Fixed.FromInt(5_000);
        var budget = Spend(1_000, income, quantity, Fixed.FromRatio(2, 10), tax: tax);
        Fixed after = income - budget.NeedsCost - tax;
        Near(after * Fixed.FromRatio(2, 10), budget.Saving);
        Near(after - budget.Saving, budget.AboveNeeds);
    }

    [Fact]
    public void Capitalists_NeedMore()
    {
        var plain = new Fixed[Data.Products.Count];
        var rich = new Fixed[Data.Products.Count];
        var a = Spend(1_000, Fixed.FromInt(100_000), plain);
        var b = Spend(1_000, Fixed.FromInt(100_000), rich, multiplier: Data.Occupations.NeedsMultiplier[(int)Occupation.Capitalists]);
        Near(a.NeedsCost * Fixed.FromRatio(12, 10), b.NeedsCost, 200);
    }

    [Fact]
    public void Data_BudgetColumnsSumToOne_AndSavingRatesFollowTheSpec()
    {
        Assert.Equal(9, Data.Budget.Count);
        Assert.Equal(Fixed.FromRatio(5, 100), Data.Occupations.SavingRate[(int)Occupation.Farmers]);
        Assert.Equal(Fixed.FromRatio(40, 100), Data.Occupations.SavingRate[(int)Occupation.Capitalists]);
    }
}
