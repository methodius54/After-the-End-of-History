using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Pops' income: wages and profit paid to pops (plan step 3.1, D5); taxes, benefits and pensions (3.2).</summary>
public class IncomesTests
{
    private static readonly StaticData Data = TestData.Static;
    private const int O = DataCounts.Occupations;

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    /// <summary>The small world with no taxes, benefits or pensions, to see wages and payouts alone.</summary>
    private static SimState UntaxedWorld()
    {
        var world = SmallWorld();
        var n = world.Nations;
        Array.Clear(n.IncomeTaxTopRate);
        Array.Clear(n.PayrollTaxRate);
        Array.Clear(n.BenefitReplacement);
        Array.Clear(n.PensionReplacement);
        return world;
    }

    /// <summary>
    /// One day's daily systems with deposits cleared first, so each pop's deposits afterwards
    /// are that day's receipts (the world starts with savings, and the monthly budget would
    /// move some into the purse).
    /// </summary>
    private static void PayDay(SimState world)
    {
        Array.Clear(world.Pops.Deposits);
        Production.Daily(world);
        Markets.Daily(world);
        Services.Daily(world);
        Spending.Daily(world);
        Incomes.Daily(world);
        NationBudgets.Daily(world);
    }

    private static int NationOf(SimState world, int pop) =>
        world.States.Owner[world.Provinces.State[world.Pops.Province[pop]]];

    [Fact]
    public void Staffing_SharesHiresAmongPops_SoTheyAddUpToStaff()
    {
        var world = SmallWorld();
        Assert.Null(SimStateLayout.FindProblem(world));
        long employed = 0, staff = 0;
        foreach (int e in world.Pops.Employed)
            employed += e;
        foreach (int s in world.Establishments.Staff)
            staff += s;
        Assert.Equal(staff, employed);
        Assert.True(employed > 0);
    }

    [Fact]
    public void Wages_ReachTheEmployedPops_Exactly()
    {
        var world = UntaxedWorld();
        PayDay(world);
        var received = new Fixed[world.States.Count * O];
        for (int i = 0; i < world.Pops.Count; i++)
            if (world.Pops.Occupation[i] != (byte)Occupation.Capitalists)
                received[world.Provinces.State[world.Pops.Province[i]] * O + world.Pops.Occupation[i]] += world.Pops.Deposits[i];
        Fixed total = Fixed.Zero;
        for (int k = 0; k < received.Length; k++)
        {
            if (k % O == (int)Occupation.Capitalists)
                continue;
            Assert.Equal(world.Scratch.WagesPaid[k], received[k]);
            total += received[k];
        }
        Assert.True(total > Fixed.Zero);

        // An employed pop's day's pay is its share of its occupation's wages; one with no job gets nothing.
        for (int i = 0; i < world.Pops.Count; i++)
            if (world.Pops.Employed[i] == 0 && world.Pops.Occupation[i] != (byte)Occupation.Capitalists)
                Assert.Equal(Fixed.Zero, world.Pops.Deposits[i]);
    }

    [Fact]
    public void HalfOfEachPositiveProfit_GoesToTheNationsCapitalists_BySize()
    {
        var world = UntaxedWorld();
        PayDay(world);
        var scratch = world.Scratch;
        var expected = new Fixed[world.NationCount];
        var people = new long[world.NationCount];
        for (int i = 0; i < world.Pops.Count; i++)
            if (world.Pops.Occupation[i] == (byte)Occupation.Capitalists)
                people[NationOf(world, i)] += world.Pops.Size[i];
        for (int c = 0; c < world.Corporations.Count; c++)
        {
            // The corporation's cash after the payout = start + profit − half the profit.
            Fixed afterPayout = world.Corporations.Cash[c] - scratch.CashAtDayStart[c];
            int home = world.Corporations.HomeNation[c];
            if (afterPayout > Fixed.Zero && people[home] > 0)
                expected[home] += afterPayout; // what's left is the other half (to truncation)
        }
        var paid = new Fixed[world.NationCount];
        for (int i = 0; i < world.Pops.Count; i++)
            if (world.Pops.Occupation[i] == (byte)Occupation.Capitalists)
                paid[NationOf(world, i)] += world.Pops.Deposits[i];
        Fixed any = Fixed.Zero;
        for (int n = 0; n < world.NationCount; n++)
        {
            Assert.Equal(scratch.Payout[n], paid[n]);
            Assert.InRange((paid[n] - expected[n]).Raw, -world.Corporations.Count, world.Corporations.Count);
            any += paid[n];
        }
        Assert.True(any > Fixed.Zero);

        // By size: two capitalist pops of one nation get the same per head, to rounding.
        int first = -1;
        for (int i = 0; i < world.Pops.Count; i++)
        {
            if (world.Pops.Occupation[i] != (byte)Occupation.Capitalists || world.Pops.Size[i] < 1_000)
                continue;
            if (first < 0) { first = i; continue; }
            if (NationOf(world, i) != NationOf(world, first))
                continue;
            Fixed a = world.Pops.Deposits[first] / Fixed.FromInt(world.Pops.Size[first]);
            Fixed b = world.Pops.Deposits[i] / Fixed.FromInt(world.Pops.Size[i]);
            Assert.InRange((a - b).Raw, -(a.Raw / 1000 + 5), a.Raw / 1000 + 5);
            break;
        }
    }

    [Fact]
    public void PaymentsMoveMoney_TheyDontMakeIt()
    {
        // Wages and payouts leave corporations and arrive in deposits: corporations' cash, pops'
        // deposits and the wages in transit are the same just before and just after Incomes runs.
        var world = SmallWorld();
        Production.Daily(world);
        Markets.Daily(world);
        Services.Daily(world);
        Fixed Total(SimState w)
        {
            Fixed t = Fixed.Zero;
            foreach (var c in w.Corporations.Cash) t += c;
            foreach (var d in w.Pops.Deposits) t += d;
            return t;
        }
        // Wages left the owners in Production and wait in scratch until Incomes pays them.
        Fixed before = Total(world);
        foreach (var paid in world.Scratch.WagesPaid) before += paid;
        Incomes.Daily(world);
        // What the state took and paid is recorded by nation, for NationBudgets to book.
        Fixed state = Fixed.Zero;
        for (int n = 0; n < world.NationCount; n++)
            state += world.Scratch.PayrollTaxPaid[n] + world.Scratch.IncomeTaxPaid[n] - world.Scratch.BenefitsPaid[n] - world.Scratch.PensionsPaid[n];
        Assert.Equal(before, Total(world) + state);
        Fixed deposits = Fixed.Zero;
        foreach (var d in world.Pops.Deposits) deposits += d;
        Assert.True(deposits > Fixed.Zero);
    }

    [Fact]
    public void Income_FollowsReceiptsAsAYearlyRate()
    {
        var world = UntaxedWorld();
        for (int day = 0; day < 6 * SimCalendar.TicksPerMonth; day++)
            SimTick.Run(world);
        Assert.Null(SimStateLayout.FindProblem(world));
        // An employed service-worker pop: income ≈ employed × wage (prices and premium aside).
        for (int i = 0; i < world.Pops.Count; i++)
        {
            if (world.Pops.Occupation[i] != (byte)Occupation.ServiceWorkers || world.Pops.Employed[i] < 10_000)
                continue;
            int s = world.Provinces.State[world.Pops.Province[i]];
            Fixed wageBill = world.States.Wage[s * O + (int)Occupation.ServiceWorkers] * Fixed.FromInt(world.Pops.Employed[i]);
            Fixed ratio = world.Pops.Income[i] / wageBill;
            Assert.InRange(ratio.Raw, Fixed.FromRatio(90, 100).Raw, Fixed.FromRatio(160, 100).Raw);
            return;
        }
        Assert.Fail("no employed service-worker pop");
    }

    [Fact]
    public void TenYears_StayInRange()
    {
        // Pops spend from deposits (3.3a); they must stay non-negative and the employment
        // bookkeeping consistent.
        var world = SmallWorld();
        for (int day = 0; day < 10 * SimCalendar.TicksPerYear; day++)
            SimTick.Run(world);
        Assert.Null(SimStateLayout.FindProblem(world));
        Fixed deposits = Fixed.Zero;
        for (int i = 0; i < world.Pops.Count; i++)
        {
            Assert.True(world.Pops.Deposits[i] >= Fixed.Zero, $"pop {i} has negative deposits");
            Assert.True(world.Pops.Income[i] >= Fixed.Zero, $"pop {i} has negative income");
            deposits += world.Pops.Deposits[i];
        }
        Assert.True(deposits > Fixed.Zero);
    }

    [Theory]
    [InlineData(5, 0)]          // under $10k: nothing
    [InlineData(20, 1600)]      // 0.4 × 40% × (20 − 10) = 1.6
    [InlineData(50, 8800)]      // 0.4 × 40% × 20 + 0.7 × 40% × 20 = 3.2 + 5.6
    [InlineData(100, 25200)]    // 3.2 + 0.7 × 40% × 50 + 40% × 20 = 3.2 + 14 + 8
    public void IncomeTax_UsesSpec030sMarginalBands(int incomePerHead, int expectedRaw10k)
    {
        Fixed tax = Incomes.IncomeTaxPerHead(Fixed.FromRatio(40, 100), Fixed.FromInt(incomePerHead));
        Assert.Equal(expectedRaw10k * 10L, tax.Raw);
    }

    [Fact]
    public void State_TakesPayrollAndIncomeTax_AndPaysBenefitsAndPensions()
    {
        // The daily systems only: weekly staffing, later in the tick, would change Employed.
        var world = SmallWorld();
        Production.Daily(world);
        Markets.Daily(world);
        Services.Daily(world);
        Incomes.Daily(world);
        var scratch = world.Scratch;
        var expectedPayroll = new Fixed[world.NationCount];
        var expectedBenefits = new Fixed[world.NationCount];
        var expectedPensions = new Fixed[world.NationCount];
        for (int s = 0; s < world.States.Count; s++)
        {
            int n = world.States.Owner[s];
            // Payroll tax on formal wages only (spec 13.1): every pop of a nation starts with the
            // same status shares, so the formal share of work is the nation's.
            Labour.WorkShares(Data, world.Pops, world.States.PopStart[s], out Fixed formal, out _);
            for (int o = 0; o < O; o++)
                expectedPayroll[n] += scratch.WagesPaid[s * O + o] * world.Nations.PayrollTaxRate[n] * formal;
            for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
            {
                int o = world.Pops.Occupation[i];
                Fixed wage = world.States.Wage[s * O + o];
                // Day 1: every spell is new, so every unemployed person is within the benefit's duration.
                if (world.Pops.Unemployed[i] > 0)
                    expectedBenefits[n] += wage * world.Nations.BenefitReplacement[n] * world.Pops.Unemployed[i] / SimCalendar.TicksPerYear;
                if (o != (int)Occupation.Capitalists)
                    expectedPensions[n] += wage * world.Nations.PensionReplacement[n] * (Fixed.FromInt(world.Pops.Size[i]) * world.Pops.RetiredShare[i]) / SimCalendar.TicksPerYear;
            }
        }
        Fixed anyTax = Fixed.Zero, anyBenefit = Fixed.Zero, anyPension = Fixed.Zero;
        for (int n = 0; n < world.NationCount; n++)
        {
            Near(expectedPayroll[n], scratch.PayrollTaxPaid[n]);
            // Incomes rounds a day's rate per person first, so allow 0.1% (and a unit per pop).
            Near(expectedBenefits[n], scratch.BenefitsPaid[n]);
            Near(expectedPensions[n], scratch.PensionsPaid[n]);
            Assert.True(scratch.IncomeTaxPaid[n] >= Fixed.Zero);
            anyTax += scratch.IncomeTaxPaid[n];
            anyBenefit += scratch.BenefitsPaid[n];
            anyPension += scratch.PensionsPaid[n];
        }
        Assert.True(anyTax > Fixed.Zero && anyBenefit > Fixed.Zero && anyPension > Fixed.Zero);
    }

    private static void Near(Fixed expected, Fixed actual)
    {
        long tolerance = expected.Raw / 1000 + 10_000;
        Assert.InRange(actual.Raw, expected.Raw - tolerance, expected.Raw + tolerance);
    }

    [Fact]
    public void IncomeTax_IsWithheldFromWages_AtTheAverageRateOfTheBands()
    {
        // With income tax only, an employed pop's deposits are its wages less the tax at its
        // wage income per head: net ÷ gross ≈ 1 − IncomeTaxPerHead(w) ÷ w.
        var world = UntaxedWorld();
        world.Nations.IncomeTaxTopRate[0] = Fixed.FromRatio(40, 100);
        var gross = UntaxedWorld();
        PayDay(world);
        PayDay(gross);
        bool checkedOne = false;
        for (int i = 0; i < world.Pops.Count; i++)
        {
            int s = world.Provinces.State[world.Pops.Province[i]];
            if (world.States.Owner[s] != 0 || world.Pops.Employed[i] < 1_000 || world.Pops.Occupation[i] == (byte)Occupation.Capitalists)
                continue;
            Fixed wage = gross.Pops.Deposits[i];
            Fixed perHead = wage * SimCalendar.TicksPerYear / world.Pops.Size[i];
            // Tax due, times the compliance of the pop's kinds of work (spec 13.1; US: 67% formal,
            // 5% self-employed at 70%, 3% informal at 0%, of the 75% in the labour force).
            Labour.WorkShares(Data, world.Pops, i, out _, out Fixed compliance);
            Fixed expected = wage - Incomes.IncomeTaxPerHead(world.Nations.IncomeTaxTopRate[0], perHead) * world.Pops.Size[i] / SimCalendar.TicksPerYear * compliance;
            Assert.InRange((world.Pops.Deposits[i] - expected).Raw, -5, 5);
            checkedOne = true;
        }
        Assert.True(checkedOne);
    }
}
