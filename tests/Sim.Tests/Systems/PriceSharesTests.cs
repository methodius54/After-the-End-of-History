using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Budget shares and splits that respond to relative prices (SPEC-035).</summary>
public class PriceSharesTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int P => Data.Products.Count;
    private static BudgetTable Table => Data.Budget;

    private static Fixed[] ReferencePrices()
    {
        var prices = new Fixed[P];
        for (int p = 0; p < P; p++)
            prices[p] = Data.Products.ReferencePrice[p];
        return prices;
    }

    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Category(string id) => Array.IndexOf(Table.Id, id);

    private static int Row(string category, string product)
    {
        int c = Category(category);
        for (int k = Table.ProductStart[c]; k < Table.ProductStart[c] + Table.ProductCount[c]; k++)
            if (Table.Product[k] == Product(product))
                return k;
        throw new ArgumentException(product);
    }

    private static (Fixed[] factor, Fixed[] split) Factors(Fixed[] prices)
    {
        var factor = new Fixed[Table.Count];
        var split = new Fixed[Table.Product.Length];
        Households.PriceFactors(Data, prices, factor, split);
        return (factor, split);
    }

    private static Fixed[] Spend(Fixed[] prices, Fixed income, bool weighted, out HouseholdBudget budget)
    {
        var quantity = new Fixed[P];
        var (factor, split) = Factors(prices);
        budget = weighted
            ? Households.Spend(Data, 1_000, income, Fixed.Zero, Fixed.FromRatio(10, 100), Fixed.One, prices,
                ReadOnlySpan<Fixed>.Empty, Fixed.Zero, factor, split, quantity)
            : Households.Spend(Data, 1_000, income, Fixed.Zero, Fixed.FromRatio(10, 100), Fixed.One, prices,
                ReadOnlySpan<Fixed>.Empty, Fixed.Zero, quantity);
        return quantity;
    }

    [Fact]
    public void Data_HasSpec035sElasticities()
    {
        Assert.Equal(Fixed.FromRatio(3, 10), Table.PriceElasticity[Category("energy")]);
        Assert.Equal(Fixed.FromRatio(13, 10), Table.PriceElasticity[Category("leisure")]);
        Assert.Equal(Fixed.FromRatio(1, 2), Table.Substitution[Category("energy")]);
        Assert.Equal(Fixed.One, Table.Substitution[Category("other_services")]);
    }

    [Fact]
    public void AtReferencePrices_TheBaseSharesAndSplitsHoldExactly()
    {
        var prices = ReferencePrices();
        var (factor, split) = Factors(prices);
        for (int c = 0; c < Table.Count; c++)
            Assert.Equal(Fixed.One, factor[c]);
        Assert.Equal(Table.Split, split);
        Fixed income = Fixed.FromInt(30_000);
        Assert.Equal(Spend(prices, income, false, out _), Spend(prices, income, true, out _));
    }

    [Fact]
    public void AtAnyPrices_SpendingAboveNeedsAddsUpToTheBudget()
    {
        // Prices from 0.6× to 1.8× reference: what's bought costs the needs basket plus spending above needs.
        var prices = ReferencePrices();
        for (int p = 0; p < P; p++)
            prices[p] = prices[p] * Fixed.FromRatio(6 + 3 * (p % 5), 10);
        var quantity = Spend(prices, Fixed.FromInt(40_000), true, out var budget);
        Fixed cost = Fixed.Zero;
        for (int p = 0; p < P; p++)
            cost += quantity[p] * prices[p];
        Fixed expected = budget.NeedsCost + budget.AboveNeeds;
        Assert.True(Fixed.Abs(cost - expected) <= expected / 1000, $"bought {cost}, budget {expected}");
        var (factor, split) = Factors(prices);
        for (int c = 0; c < Table.Count; c++)
        {
            Assert.InRange(factor[c].Raw, Households.MinPriceFactor.Raw, Households.MaxPriceFactor.Raw);
            Fixed sum = Fixed.Zero;
            for (int k = Table.ProductStart[c]; k < Table.ProductStart[c] + Table.ProductCount[c]; k++)
                sum += split[k];
            Assert.Equal(Fixed.One, sum);
        }
    }

    [Fact]
    public void DoublingEnergyPrices_RaisesItsMoneyShare_AndCutsItsQuantityBy15To21Percent()
    {
        // SPEC-035's check, on the share rule at fixed spending above needs (in a whole budget the
        // needs basket also gets dearer): f = 1 + 0.7 × 1 = 1.7, share' = s f ÷ (1 + s × 0.7),
        // quantity ratio = share' ÷ s ÷ 2: a 20.5% cut at the poorest band's 10%, 16.7% at the richest's 3%.
        var prices = ReferencePrices();
        prices[Product("electricity")] *= 2;
        prices[Product("refined_fuel")] *= 2;
        var (factor, _) = Factors(prices);
        int energy = Category("energy");
        Assert.Equal(Fixed.FromRatio(17, 10), factor[energy]);
        foreach (int income in new[] { 5, 20, 55, 110 })
        {
            Fixed perHead = Fixed.FromInt(income);
            Fixed share = Households.BandShare(Table, energy, perHead);
            Fixed norm = Fixed.One;
            for (int c = 0; c < Table.Count; c++)
                norm += Households.BandShare(Table, c, perHead) * (factor[c] - Fixed.One);
            Fixed newShare = share * factor[energy] / norm;
            Assert.True(newShare > share, "energy's money share didn't rise");
            Fixed cut = Fixed.One - newShare / share / 2;
            Assert.InRange(cut.Raw, Fixed.FromRatio(15, 100).Raw, Fixed.FromRatio(21, 100).Raw);
        }
    }

    [Fact]
    public void DoublingFuelAlone_ShiftsEnergyTowardElectricity()
    {
        // σ = 0.5: fuel's factor is 1.5, so its money split rises (0.58 → 0.67) and electricity's
        // falls (0.42 → 0.33), but electricity's share of the units bought (at reference value)
        // rises from 0.42 to about 0.49: SPEC-035's "raises electricity's split" holds in quantity.
        var prices = ReferencePrices();
        prices[Product("refined_fuel")] *= 2;
        var (_, split) = Factors(prices);
        int e = Row("energy", "electricity"), f = Row("energy", "refined_fuel");
        Assert.True(split[e] < Table.Split[e]);
        Fixed electricityUnits = split[e], fuelUnits = split[f] / 2;
        Fixed quantityShare = electricityUnits / (electricityUnits + fuelUnits);
        Assert.InRange(quantityShare.Raw, Fixed.FromRatio(48, 100).Raw, Fixed.FromRatio(50, 100).Raw);

        // In a whole budget, more electricity is bought above needs.
        var before = Spend(ReferencePrices(), Fixed.FromInt(50_000), true, out _);
        var after = Spend(prices, Fixed.FromInt(50_000), true, out _);
        Assert.True(after[Product("electricity")] > before[Product("electricity")]);
    }

    [Fact]
    public void ADearNecessity_SqueezesTheOtherCategories()
    {
        var prices = ReferencePrices();
        prices[Product("processed_food")] = prices[Product("processed_food")] * 3 / 2;
        var before = Spend(ReferencePrices(), Fixed.FromInt(30_000), true, out _);
        var after = Spend(prices, Fixed.FromInt(30_000), true, out _);
        Assert.True(after[Product("leisure")] < before[Product("leisure")]);
        Assert.True(after[Product("processed_food")] * prices[Product("processed_food")]
            > before[Product("processed_food")] * Data.Products.ReferencePrice[Product("processed_food")], "food's money didn't rise");
    }

    [Fact]
    public void Factors_AreHeldToHalfAndDoubleTheBase()
    {
        var prices = ReferencePrices();
        prices[Product("leisure")] *= 10;      // 1 − 0.3 × 9 < 0.5
        prices[Product("healthcare")] *= 10;   // 1 + 0.5 × 9 > 2
        var (factor, _) = Factors(prices);
        Assert.Equal(Households.MinPriceFactor, factor[Category("leisure")]);
        Assert.Equal(Households.MaxPriceFactor, factor[Category("healthcare")]);
    }
}
