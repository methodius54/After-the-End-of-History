using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Pops' spending through the household purse (plan step 3.3a, spec 7.2, 7.4, 7.7; SPEC-032).</summary>
public class SpendingTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int P => Data.Products.Count;

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    private static Fixed[] ReferencePrices()
    {
        var prices = new Fixed[P];
        for (int p = 0; p < P; p++)
            prices[p] = Data.Products.ReferencePrice[p];
        return prices;
    }

    private static int Product(string id)
    {
        for (int p = 0; p < P; p++)
            if (Data.Products.Id[p] == id)
                return p;
        throw new ArgumentException(id);
    }

    /// <summary>A populated state of the world.</summary>
    private static int PopulatedState(SimState world)
    {
        for (int s = 0; s < world.States.Count; s++)
            if (world.States.PopCount[s] > 0)
            {
                long people = 0;
                for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
                    people += world.Pops.Size[i];
                if (people > 0)
                    return s;
            }
        throw new InvalidOperationException("no people");
    }

    [Fact]
    public void PublicProvision_FreesIncome_ForOtherSpending()
    {
        // The same people and income, with healthcare free at the point of use: they use as much
        // healthcare (needs and shares are of use) and spend the money freed on everything else.
        var prices = ReferencePrices();
        var paid = new Fixed[P];
        var free = new Fixed[P];
        Array.Fill(paid, Fixed.One);
        Array.Fill(free, Fixed.One);
        int healthcare = Product("healthcare");
        free[healthcare] = Fixed.Zero;
        var a = new Fixed[P];
        var b = new Fixed[P];
        Fixed income = Fixed.FromInt(50_000_000);
        Households.Spend(Data, 1_000, income, Fixed.Zero, Fixed.Zero, Fixed.One, prices, paid, Fixed.Zero, a);
        Households.Spend(Data, 1_000, income, Fixed.Zero, Fixed.Zero, Fixed.One, prices, free, Fixed.Zero, b);
        int food = Product("processed_food");
        Assert.True(b[food] > a[food], "freed income bought no more food");
        Assert.True(b[healthcare] >= a[healthcare], "free healthcare was used less");
    }

    [Fact]
    public void WealthEffect_AddsToSpending_AndIsNotSaved()
    {
        var prices = ReferencePrices();
        var without = new Fixed[P];
        var with = new Fixed[P];
        Fixed income = Fixed.FromInt(50_000_000), rate = Fixed.FromRatio(10, 100);
        var a = Households.Spend(Data, 1_000, income, Fixed.Zero, rate, Fixed.One, prices, ReadOnlySpan<Fixed>.Empty, Fixed.Zero, without);
        var b = Households.Spend(Data, 1_000, income, Fixed.Zero, rate, Fixed.One, prices, ReadOnlySpan<Fixed>.Empty, Fixed.FromInt(1_000_000), with);
        Assert.Equal(a.Saving, b.Saving);
        Assert.InRange((b.AboveNeeds - a.AboveNeeds - Fixed.FromInt(1_000_000)).Raw, -100, 100);
    }

    [Fact]
    public void MonthlyBudget_MovesTheMonthsSpendingFromDepositsToThePurse()
    {
        var world = SmallWorld();
        int s = PopulatedState(world);
        int start = world.States.PopStart[s], end = start + world.States.PopCount[s];
        Fixed depositsBefore = Fixed.Zero;
        for (int i = start; i < end; i++)
            depositsBefore += world.Pops.Deposits[i];
        Array.Clear(world.States.HouseholdCash); // nothing left over to refund
        Spending.MonthlyState(world, s);

        Fixed depositsAfter = Fixed.Zero, contributions = Fixed.Zero;
        for (int i = start; i < end; i++)
        {
            depositsAfter += world.Pops.Deposits[i];
            contributions += world.Pops.Contribution[i];
            Assert.True(world.Pops.Deposits[i] >= Fixed.Zero);
        }
        Assert.True(contributions > Fixed.Zero);
        Assert.Equal(depositsBefore - contributions, depositsAfter);
        Assert.Equal(contributions, world.States.HouseholdCash[s]);

        // A day's demand × 30 is the month's spending at the value of use; pops pay all of it
        // for goods and their private share for services, so it is at least what they put in.
        Fixed month = Fixed.Zero;
        for (int p = 0; p < P; p++)
            month += world.States.HouseholdDemand[s * P + p];
        month *= SimCalendar.TicksPerMonth;
        Assert.True(month >= contributions - Fixed.FromInt(1), $"demand {month} below contributions {contributions}");
    }

    [Fact]
    public void Leftover_GoesBackToThePops_ByWhatTheyPutIn()
    {
        var world = SmallWorld();
        int s = PopulatedState(world);
        int start = world.States.PopStart[s], end = start + world.States.PopCount[s];
        Fixed leftover = Fixed.FromInt(1_000);
        Fixed contributions = Fixed.Zero, before = Fixed.Zero;
        for (int i = start; i < end; i++)
        {
            contributions += world.Pops.Contribution[i];
            before += world.Pops.Deposits[i];
        }
        Assert.True(contributions > Fixed.Zero, "the seeded budget put nothing in");
        var expected = new Fixed[end - start];
        for (int i = start; i < end; i++)
            expected[i - start] = world.Pops.Deposits[i] + leftover * world.Pops.Contribution[i] / contributions;

        // Deposits after = before + refund − the new month's contribution.
        world.States.HouseholdCash[s] = leftover;
        var refunded = new Fixed[world.Pops.Count];
        Spending.MonthlyState(world, s);
        for (int i = start; i < end; i++)
            refunded[i] = world.Pops.Deposits[i] + world.Pops.Contribution[i];
        for (int i = start; i < end; i++)
            Assert.InRange((refunded[i] - expected[i - start]).Raw, -2, 2);
    }

    [Fact]
    public void Purses_PayWhatSellersReceive_AndNeverGoNegative_ForAYear()
    {
        // The money invariant (MoneyInvariantTests) shows no money appears; here, the purses and
        // deposits stay non-negative while pops buy every day.
        var world = SmallWorld();
        for (int day = 0; day < SimCalendar.TicksPerYear; day++)
        {
            SimTick.Run(world);
            for (int s = 0; s < world.States.Count; s++)
                Assert.True(world.States.HouseholdCash[s] >= Fixed.Zero, $"day {day}: state {s}'s purse is {world.States.HouseholdCash[s]}");
        }
        for (int i = 0; i < world.Pops.Count; i++)
            Assert.True(world.Pops.Deposits[i] >= Fixed.Zero, $"pop {i} has negative deposits");
        Assert.Null(SimStateLayout.FindProblem(world));
    }

    [Fact]
    public void ShortMarket_HouseholdsGetLess_AndThePurseKeepsTheRest()
    {
        // Halve one region's processed-food producers: the market goes short and households, part
        // of the stand-in (served after contracts and firms, M2.2), get less than they ordered;
        // their purse keeps what it couldn't spend.
        var fresh = SmallWorld();
        int food = Product("processed_food"), lines = Data.Lines.Count;
        int region = fresh.States.Region[PopulatedState(fresh)];
        int m = region * P + food;
        for (int s = 0; s < fresh.States.Count; s++)
            if (fresh.States.Region[s] == region)
                for (int l = 0; l < lines; l++)
                    if (Data.Lines.Output[l] == food)
                        for (int g = 0; g < DataCounts.GenerationsPerLine; g++)
                            fresh.Establishments.Capital[(s * lines + l) * DataCounts.GenerationsPerLine + g] /= 2;
        Production.Daily(fresh);
        Markets.Daily(fresh);
        Assert.True(fresh.Markets.FillRatio[m] < Fixed.FromRatio(95, 100), $"fill {fresh.Markets.FillRatio[m]}");
        Assert.True(fresh.Scratch.HouseholdMoney[m] > Fixed.Zero, "households ordered nothing");
        Fixed ordered = fresh.Scratch.HouseholdMoney[m];
        Fixed paid = fresh.Scratch.HouseholdPaid[m];
        Assert.True(paid < ordered, "households paid for all they ordered in a short market");
        Assert.True(paid > Fixed.Zero, "households got nothing");
        // The purses pay exactly what households paid sellers, and keep the rest for the refund.
        Services.Daily(fresh);
        Fixed before = Fixed.Zero, after = Fixed.Zero;
        foreach (var c in fresh.States.HouseholdCash)
            before += c;
        Spending.Daily(fresh);
        foreach (var c in fresh.States.HouseholdCash)
            after += c;
        Fixed paidEverywhere = Fixed.Zero;
        for (int k = 0; k < fresh.Markets.Count; k++)
            paidEverywhere += fresh.Scratch.HouseholdPaid[k];
        Assert.Equal(paidEverywhere, before - after);
    }
}
