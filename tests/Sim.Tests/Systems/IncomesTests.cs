using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Pops' income: wages and profit paid to pops (plan step 3.1, D5).</summary>
public class IncomesTests
{
    private static readonly StaticData Data = TestData.Static;
    private const int O = DataCounts.Occupations;

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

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
        var world = SmallWorld();
        SimTick.Run(world);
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
        var world = SmallWorld();
        SimTick.Run(world);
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
        Assert.Equal(before, Total(world));
        Fixed deposits = Fixed.Zero;
        foreach (var d in world.Pops.Deposits) deposits += d;
        Assert.True(deposits > Fixed.Zero);
    }

    [Fact]
    public void Income_FollowsReceiptsAsAYearlyRate()
    {
        var world = SmallWorld();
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
        // No spending until 3.3, so deposits only grow; they must stay non-negative and the
        // employment bookkeeping consistent.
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
}
