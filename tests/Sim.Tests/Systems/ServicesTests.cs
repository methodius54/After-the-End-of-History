using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Stores;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>The services layer (Phase 1 spec 4.2; plan step 2.4b).</summary>
public class ServicesTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Category(string id) => Array.IndexOf(Data.Products.Id, id) - Data.FirstService;
    private static int C => Data.ServiceCount;
    private const int Buyers = ServiceStore.Buyers;

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    private static Fixed TotalCash(SimState world)
    {
        Fixed total = Fixed.Zero;
        foreach (var c in world.Corporations.Cash)
            total += c;
        foreach (var c in world.States.HouseholdCash)
            total += c; // households pay from their purses (3.3a)
        foreach (var b in world.Nations.Budget)
            total += b; // and the state pays the public share of their use,
        foreach (var b in world.Scratch.PublicServicesPaid)
            total -= b; // charged to its budget later in the day (NationBudgets)
        return total;
    }

    /// <summary>A state with capacity in the category, or -1.</summary>
    private static int StateWithCapacity(SimState world, int category)
    {
        for (int s = 0; s < world.States.Count; s++)
            if (world.Services.Capacity[s * C + category] > Fixed.Zero)
                return s;
        return -1;
    }

    [Fact]
    public void Generator_SetsPublicSharesAndPrices()
    {
        var world = SmallWorld();
        int admin = Category("administration"), health = Category("healthcare"), leisure = Category("leisure");
        for (int s = 0; s < world.States.Count; s++)
        {
            Assert.Equal(Fixed.One, world.Services.ProvisionPublicShare[s * C + admin]);
            Assert.Equal(Fixed.Zero, world.Services.ProvisionPublicShare[s * C + leisure]);
            if (world.States.Owner[s] == (int)Major.UnitedStates)
                Assert.Equal(Fixed.FromRatio(45, 100), world.Services.ProvisionPublicShare[s * C + health]);
            if (world.States.Owner[s] == (int)Major.Europe)
                Assert.Equal(Fixed.FromRatio(80, 100), world.Services.ProvisionPublicShare[s * C + health]);
            Assert.Equal(Services.ReferenceBatchPrice(Data, health), world.Services.Price[s * C + health]);
        }
    }

    [Fact]
    public void CapacityAndFirmDemand_AreWhatProductionRecorded()
    {
        var world = SmallWorld();
        Production.Daily(world);
        Services.Daily(world);
        var capacity = new Fixed[world.Services.Count];
        for (int row = 0; row < world.Scratch.ServiceOutput.Length; row++)
        {
            int s = row / Data.Lines.Count;
            int product = Data.Lines.Output[row % Data.Lines.Count];
            if (Data.Products.Kind[product] == ProductKind.Service)
                capacity[s * C + product - Data.FirstService] += world.Scratch.ServiceOutput[row];
        }
        var firms = new Fixed[world.Services.Count];
        for (int e = 0; e < world.Establishments.Count; e++)
            for (int c = 0; c < C; c++)
                firms[e / Data.Buildings.Count * C + c] += world.Scratch.ServiceOrder[e * C + c];
        Fixed anyFirms = Fixed.Zero;
        for (int r = 0; r < world.Services.Count; r++)
        {
            Assert.Equal(capacity[r], world.Services.Capacity[r]);
            Assert.Equal(firms[r], world.Services.Demand[r * Buyers + (int)ServiceBuyer.Firms]);
            anyFirms += firms[r];
        }
        Assert.True(anyFirms > Fixed.Zero); // business services, in recipes
    }

    [Fact]
    public void BalancedStart_NothingShort_PricesHold()
    {
        var world = SmallWorld();
        Production.Daily(world);
        Services.Daily(world);
        for (int r = 0; r < world.Services.Count; r++)
        {
            Assert.Equal(Fixed.Zero, world.Services.WaitingShare[r]);
            Assert.Equal(Services.ReferenceBatchPrice(Data, r % C), world.Services.Price[r]);
        }
    }

    [Fact]
    public void WithoutTheStandIn_MoneyOnlyMovesBetweenCorporations()
    {
        // Short or not, what firms, households and the state pay is exactly what providers receive.
        foreach (int times in new[] { 0, 3 })
        {
            var world = SmallWorld();
            Production.Daily(world);
            Array.Clear(world.Services.StandInBase);
            if (times > 0)
            {
                // Make business services short: firms' orders × 3.
                int b = Category("business_services");
                for (int e = 0; e < world.Establishments.Count; e++)
                    world.Scratch.ServiceOrder[e * C + b] *= times;
            }
            Fixed before = TotalCash(world);
            Services.Daily(world);
            Assert.Equal(before, TotalCash(world));
        }
    }

    [Fact]
    public void Shortage_ServesEveryoneTheSameShare_AndRaisesTheClearingPrice()
    {
        var world = SmallWorld();
        Production.Daily(world);
        int leisure = Category("leisure");
        int s = StateWithCapacity(world, leisure);
        Services.Daily(world); // capacity known
        s = StateWithCapacity(world, leisure);
        Assert.True(s >= 0);
        int r = s * C + leisure;

        world = SmallWorld();
        Production.Daily(world);
        world.Services.StandInBase[r] *= 4; // the pops want far more leisure than exists
        Fixed before = world.Services.Price[r];
        Services.Daily(world);
        Assert.True(world.Services.Price[r] > before);
        Assert.Equal(Fixed.Zero, world.Services.WaitingShare[r]); // leisure is private: no waiting list
        // Quality reads staff per head, not demand (SPEC-028): excess demand shows in the price and waiting.
    }

    [Fact]
    public void PublicShortage_BecomesAWaitingShare_AndAdministrationPriceIsFixed()
    {
        var world = SmallWorld();
        Production.Daily(world);
        Services.Daily(world);
        int health = Category("healthcare"), admin = Category("administration");
        int sh = StateWithCapacity(world, health), sa = StateWithCapacity(world, admin);
        Assert.True(sh >= 0 && sa >= 0);

        world = SmallWorld();
        Production.Daily(world);
        world.Services.StandInBase[sh * C + health] *= 2;
        world.Services.StandInBase[sa * C + admin] *= 2;
        Fixed adminPrice = world.Services.Price[sa * C + admin];
        Services.Daily(world);
        int rh = sh * C + health;
        // SPEC-039: buyers who pay are served first; the public part gets what they leave.
        int pool = Services.Pool(world, rh);
        Fixed served = Services.PublicServedShare(world, pool);
        Assert.True(served < Fixed.One);
        Assert.True(Services.ServedShare(world, pool) >= served, "the public part was served before the paying buyers");
        Assert.Equal(Fixed.One - served, world.Services.WaitingShare[rh]);
        Assert.True(world.Services.WaitingShare[sa * C + admin] > Fixed.Zero);
        Assert.Equal(adminPrice, world.Services.Price[sa * C + admin]);
    }

    [Fact]
    public void DigitalServices_ClearAcrossTheRegion()
    {
        // A state's business-services demand is served from its region's pool: with its own
        // capacity removed, its firms are still served by the region's other providers.
        var world = TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 600 }); // several states per region
        Production.Daily(world);
        int bs = Category("business_services");
        Fixed Made(int state)
        {
            Fixed made = Fixed.Zero;
            for (int l = 0; l < Data.Lines.Count; l++)
                if (Data.Lines.Output[l] == Data.FirstService + bs)
                    made += world.Scratch.ServiceOutput[state * Data.Lines.Count + l];
            return made;
        }
        int target = -1;
        for (int s = 0; s < world.States.Count && target < 0; s++)
        {
            bool firms = false;
            for (int b = 0; b < Data.Buildings.Count; b++)
                if (world.Scratch.ServiceOrder[(s * Data.Buildings.Count + b) * C + bs] > Fixed.Zero) firms = true;
            bool otherMaker = false;
            for (int o = 0; o < world.States.Count; o++)
                if (o != s && world.States.Region[o] == world.States.Region[s] && Made(o) > Fixed.Zero) otherMaker = true;
            if (firms && otherMaker) target = s;
        }
        Assert.True(target >= 0);
        // Remove the target's own business-services output.
        for (int l = 0; l < Data.Lines.Count; l++)
            if (Data.Lines.Output[l] == Data.FirstService + bs)
                world.Scratch.ServiceOutput[target * Data.Lines.Count + l] = Fixed.Zero;
        Services.Daily(world);
        int r = target * C + bs;
        Assert.Equal(Fixed.Zero, world.Services.Capacity[r]);
        int pool = Services.Pool(world, r);
        Assert.True(pool >= world.Services.Count);
        Assert.True(Services.ServedShare(world, pool) > Fixed.Zero); // served by the region's other states
    }

    [Fact]
    public void Quality_FollowsTheFormula()
    {
        // Q = 0.5 × min(1.5, S ÷ S_ref) + 0.3 × education index (1) + 0.2 × min(2, a ÷ a_ref), with
        // S the pool's staff per head and S_ref = staff per level at a_ref × use per head ÷ output.
        var world = SmallWorld();
        Production.Daily(world);
        Services.Daily(world);
        int leisure = Category("leisure");
        int s = StateWithCapacity(world, leisure);
        int r = s * C + leisure;
        Services.References(world.Data, leisure, out Fixed aRef, out Fixed refStaff, out Fixed refOutput);
        Fixed staffTerm = Fixed.Min(Fixed.FromRatio(3, 2), Fixed.MulDiv(world.Scratch.PoolStaff[r], refOutput, world.Scratch.PoolPopulation[r] * refStaff));
        Fixed computeTerm = Fixed.Min(Fixed.FromInt(2), world.Scratch.PoolAutomation[r] / world.Scratch.PoolCapacity[r] / aRef);
        Fixed expected = Fixed.FromRatio(5, 10) * staffTerm + Fixed.FromRatio(3, 10) + Fixed.FromRatio(2, 10) * computeTerm;
        Assert.True(world.Scratch.PoolStaff[r] > Fixed.Zero && world.Scratch.PoolPopulation[r] > Fixed.Zero);
        Assert.Equal(Fixed.Clamp(expected, Fixed.Zero, Fixed.FromRatio(3, 2)), world.Services.Quality[r]);
    }

    [Theory]
    [InlineData("healthcare")]
    [InlineData("education")]
    [InlineData("software_digital")]
    public void Quality_IsOneAtTheOecdReference_AndMovesWithStaffAndAutomation(string id)
    {
        var world = SmallWorld();
        int c = Category(id);
        Services.References(world.Data, c, out Fixed aRef, out Fixed refStaff, out Fixed refOutput);
        Fixed population = Fixed.FromInt(10_000_000);
        Fixed atReference = Fixed.MulDiv(population, refStaff, refOutput); // staff per head = S_ref
        Fixed Near(Fixed value) => Fixed.Abs(value) <= Fixed.FromRatio(2, 1000) ? Fixed.Zero : value;
        Assert.Equal(Fixed.Zero, Near(Services.Quality(world, c, atReference, population, aRef) - Fixed.One));
        // Half the staff per head: the staff term halves, 1 − 0.25.
        Assert.Equal(Fixed.Zero, Near(Services.Quality(world, c, atReference / 2, population, aRef) - Fixed.FromRatio(75, 100)));
        // Twice the reference automation: the compute term doubles, 1 + 0.2; more is capped there.
        Assert.Equal(Fixed.Zero, Near(Services.Quality(world, c, atReference, population, aRef * 2) - Fixed.FromRatio(12, 10)));
        Assert.Equal(Services.Quality(world, c, atReference, population, aRef * 2), Services.Quality(world, c, atReference, population, Fixed.One));
        // Staff per head is capped at 1.5× the reference: 0.75 + 0.3 + 0.4 = 1.45 while the education index is 1.
        Assert.Equal(Fixed.FromRatio(145, 100), Services.Quality(world, c, atReference * 3, population, Fixed.One));
        Assert.Equal(Fixed.FromRatio(3, 10), Services.Quality(world, c, Fixed.Zero, population, Fixed.Zero)); // education term only
    }
}
