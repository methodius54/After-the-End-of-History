using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>
/// Mixed provision (spec 4.2, SPEC-039, plan step 3.3c): paying buyers are served first, the
/// public part waits, and pops who can afford it buy their waiting public use privately.
/// </summary>
public class MixedProvisionTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int C => Data.ServiceCount;
    private static int Health => Array.IndexOf(Data.Products.Id, "healthcare") - Data.FirstService;

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    /// <summary>A state with people, healthcare capacity and a mixed public share.</summary>
    private static int MixedState(SimState world)
    {
        for (int s = 0; s < world.States.Count; s++)
        {
            int r = s * C + Health;
            Fixed share = world.Services.ProvisionPublicShare[r];
            if (share > Fixed.Zero && share < Fixed.One && world.Services.Capacity[r] > Fixed.Zero
                    && Services.HouseholdUse(world, r) > Fixed.Zero)
                return s;
        }
        throw new InvalidOperationException("no mixed state with healthcare");
    }

    /// <summary>A small world one day in, with state <paramref name="s"/>'s healthcare made short by tripling its stand-in.</summary>
    private static SimState ShortHealthcare(out int s)
    {
        var probe = SmallWorld();
        Production.Daily(probe);
        Services.Daily(probe);
        s = MixedState(probe);
        var world = SmallWorld();
        Production.Daily(world);
        world.Services.StandInBase[s * C + Health] *= 3;
        return world;
    }

    [Fact]
    public void ShortPool_ServesPayingBuyersFirst_AndThePublicPartWaits()
    {
        var world = ShortHealthcare(out int s);
        Services.Daily(world);
        int r = s * C + Health, pool = Services.Pool(world, r);
        var scratch = world.Scratch;
        Fixed paying = Services.ServedShare(world, pool), serving = Services.PublicServedShare(world, pool);
        Assert.True(scratch.PoolDemand[pool] > scratch.PoolCapacity[pool], "the pool isn't short");
        Assert.Equal(Fixed.One, paying); // the paying part fits in capacity here
        Assert.True(serving < Fixed.One);
        Assert.Equal(Fixed.One - serving, world.Services.WaitingShare[r]);
        // Everything the pool can deliver is delivered, to the paying buyers first.
        Fixed publicDemand = scratch.PoolPublicDemand[pool];
        Fixed delivered = (scratch.PoolDemand[pool] - publicDemand) * paying + publicDemand * serving;
        Fixed gap = Fixed.Abs(delivered - scratch.PoolCapacity[pool]);
        Assert.True(gap <= scratch.PoolCapacity[pool] / 1000, $"delivered {delivered} of capacity {scratch.PoolCapacity[pool]}"); // shares have 4 decimals
    }

    [Fact]
    public void HouseholdsGoingPrivate_PayFromThePurse_AndLengthenTheQueueForTheRest()
    {
        var stay = ShortHealthcare(out int s);
        var go = ShortHealthcare(out _);
        int r = s * C + Health;
        go.States.HouseholdPrivateShare[r] = Fixed.One;
        Fixed stayCash = stay.States.HouseholdCash[s], goCash = go.States.HouseholdCash[s];
        Services.Daily(stay);
        Services.Daily(go);
        int pool = Services.Pool(stay, r);
        Assert.True(go.Scratch.PoolPublicDemand[pool] < stay.Scratch.PoolPublicDemand[pool]);
        Assert.True(goCash - go.States.HouseholdCash[s] > stayCash - stay.States.HouseholdCash[s],
            "households going private paid no more from their purse");
        // Capacity is fixed: those who go private are served first, so the same shortfall falls on
        // a smaller public queue, which waits longer (the two-tier effect; the private price,
        // rising by the gap rule, is what limits it).
        Assert.True(go.Services.WaitingShare[r] > stay.Services.WaitingShare[r], "the rest didn't wait longer");
        Assert.True(go.Scratch.PublicServicesPaid[go.States.Owner[s]] < stay.Scratch.PublicServicesPaid[stay.States.Owner[s]],
            "the state paid as much for less public use");
    }

    private static Fixed PrivateShareAfterBudget(Fixed waiting, Fixed priceFactor, out int s)
    {
        var world = SmallWorld();
        Production.Daily(world);
        Services.Daily(world);
        s = MixedState(world);
        int r = s * C + Health;
        world.Services.WaitingShare[r] = waiting;
        world.Services.Price[r] *= priceFactor;
        Spending.MonthlyState(world, s);
        return world.States.HouseholdPrivateShare[r];
    }

    [Fact]
    public void WithNoWaiting_NobodyGoesPrivate()
    {
        Assert.Equal(Fixed.Zero, PrivateShareAfterBudget(Fixed.Zero, Fixed.One, out _));
    }

    [Fact]
    public void WaitingPops_GoPrivate_LessSoWhenPrivateCareIsDear()
    {
        Fixed cheap = PrivateShareAfterBudget(Fixed.One, Fixed.One, out _);
        Fixed dear = PrivateShareAfterBudget(Fixed.One, Fixed.FromInt(2), out _);
        Assert.True(cheap > Fixed.Zero && cheap <= Fixed.One, $"private share {cheap}");
        Assert.True(dear < cheap, $"doubling the price: {cheap} -> {dear}");
    }

    [Fact]
    public void GoingPrivate_IsPaidFromSpendingAboveNeeds_NotFromSavings()
    {
        // The same month with and without a waiting list: the pops' total spending barely moves
        // (the needs basket's part of healthcare costs more, and a smaller budget above needs
        // lowers durables targets, which 3.3b's rule leaves in deposits), while some go private.
        var calm = SmallWorld();
        Production.Daily(calm);
        Services.Daily(calm);
        int s = MixedState(calm);
        var waiting = SmallWorld();
        Production.Daily(waiting);
        Services.Daily(waiting);
        waiting.Services.WaitingShare[s * C + Health] = Fixed.One;
        Spending.MonthlyState(calm, s);
        Spending.MonthlyState(waiting, s);
        Fixed a = calm.States.HouseholdCash[s], b = waiting.States.HouseholdCash[s];
        Assert.True(Fixed.Abs(b - a) < a / 50, $"spending moved from {a} to {b}: going private wasn't paid from spending above needs");
        Assert.True(waiting.States.HouseholdPrivateShare[s * C + Health] > Fixed.Zero);
    }

    [Fact]
    public void ShortHealthcare_ForAYear_KeepsTheMoneyInvariant_AndRichPopsGoPrivate()
    {
        var world = TestWorldGenerator.Generate(Data, 2037, new TestWorldConfig { ProvinceCount = 300 });
        // Halve every state's healthcare capacity's worth by doubling its stand-in.
        for (int r = Health; r < world.Services.Count; r += C)
            world.Services.StandInBase[r] *= 2;
        bool anyPrivate = false, anyWaiting = false;
        for (int day = 0; day < 120; day++)
        {
            Fixed before = MoneyTotal(world);
            SimTick.Run(world, Array.Empty<Sim.Core.Commands.Command>());
            Assert.Equal(world.Scratch.MoneyFromNowhere[0], MoneyTotal(world) - before);
            foreach (Fixed cash in world.States.HouseholdCash)
                Assert.True(cash >= Fixed.Zero, $"day {day}: a purse is {cash}");
        }
        for (int r = Health; r < world.Services.Count; r += C)
        {
            anyWaiting |= world.Services.WaitingShare[r] > Fixed.Zero;
            anyPrivate |= world.States.HouseholdPrivateShare[r] > Fixed.Zero;
            Assert.True(world.States.HouseholdPrivateShare[r] <= Fixed.One);
        }
        Assert.True(anyWaiting, "no healthcare queue anywhere");
        Assert.True(anyPrivate, "nobody went private");
    }

    private static Fixed MoneyTotal(SimState state)
    {
        Fixed total = Fixed.Zero;
        for (int i = 0; i < state.Corporations.Cash.Length; i++) total += state.Corporations.Cash[i];
        for (int i = 0; i < state.Pops.Deposits.Length; i++) total += state.Pops.Deposits[i];
        for (int i = 0; i < state.Nations.Budget.Length; i++) total += state.Nations.Budget[i];
        for (int i = 0; i < state.States.HouseholdCash.Length; i++) total += state.States.HouseholdCash[i];
        return total;
    }
}
