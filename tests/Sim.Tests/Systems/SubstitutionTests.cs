using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests.Systems;

/// <summary>Substitution of short goods (spec 7.6; SPEC-038, option C; plan step 3.3c).</summary>
public class SubstitutionTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int P => Data.Products.Count;
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);

    private static SimState SmallWorld() =>
        TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 60 });

    /// <summary>A state with people; its households' daily money per product after a monthly budget with <paramref name="setUp"/> applied first.</summary>
    private static (Fixed[] demand, SimState world) Budget(Action<SimState, int>? setUp, out int s)
    {
        var world = SmallWorld();
        s = PopulatedState(world);
        setUp?.Invoke(world, s);
        Spending.MonthlyState(world, s);
        var demand = new Fixed[P];
        Array.Copy(world.States.HouseholdDemand, s * P, demand, 0, P);
        return (demand, world);
    }

    /// <summary>The first state with people and public healthcare.</summary>
    private static int PopulatedState(SimState world)
    {
        int health = Product("healthcare") - Data.FirstService;
        for (int st = 0; st < world.States.Count; st++)
        {
            long people = 0;
            for (int i = world.States.PopStart[st]; i < world.States.PopStart[st] + world.States.PopCount[st]; i++)
                people += world.Pops.Size[i];
            if (people > 0 && world.Services.ProvisionPublicShare[st * Data.ServiceCount + health] > Fixed.Zero)
                return st;
        }
        throw new InvalidOperationException("no people");
    }

    private static void SetFill(SimState world, int s, string product, Fixed fill) =>
        world.Markets.FillRatio[Markets.OutputMarket(world, s, Product(product))] = fill;

    /// <summary>Units a day: the purse's money ÷ the unit price the pops face.</summary>
    private static Fixed Units(SimState world, int s, Fixed[] demand, string product)
    {
        int p = Product(product);
        int m = Markets.OutputMarket(world, s, p);
        Fixed price = Markets.PopsPrice(world, world.States.Owner[s], m, out _) / Data.Products.Batch[p];
        return demand[p] / price;
    }

    private static void Near(Fixed expected, Fixed actual, string what)
    {
        Fixed gap = Fixed.Abs(expected - actual);
        Assert.True(gap <= Fixed.Abs(expected) / 200 + Fixed.FromRatio(1, 100), $"{what}: expected {expected}, got {actual}");
    }

    [Fact]
    public void Data_HasSpec76sSubstitutes()
    {
        var t = Data.Substitutions;
        Assert.Equal(6, t.Count);
        int cars = Array.IndexOf(t.From, Product("cars"));
        Assert.Equal(-1, t.To[cars]); // keep the old car
        int electricity = Array.IndexOf(t.From, Product("electricity"));
        Assert.Equal(Product("refined_fuel"), t.To[electricity]);
        Assert.Equal(Fixed.FromRatio(17, 10), t.UnitsPerUnit[electricity]);
        Assert.True(t.ByValue[Array.IndexOf(t.From, Product("consumer_electronics"))]);
        Assert.DoesNotContain(Product("housing"), t.From);
        for (int k = 0; k < t.Count; k++)
            Assert.Equal(Fixed.FromRatio(1, 2), t.MaxShare[k]);
    }

    [Fact]
    public void FullMarkets_ChangeNothing()
    {
        var (a, _) = Budget(null, out _);
        var (b, _) = Budget((w, s) => w.Markets.FillRatio[Markets.OutputMarket(w, s, Product("grain"))] = Fixed.FromRatio(1, 2), out _);
        Assert.Equal(a, b); // grain isn't a household good: no substitution
    }

    [Theory]
    [InlineData(70, 30)]
    [InlineData(40, 50)] // at most half is replaced
    public void ShortProcessedFood_MovesTheShortfallToStaples_OneTonneForOne(int fillPercent, int replacedPercent)
    {
        var (calm, world) = Budget(null, out int s);
        var (shortWorld, w2) = Budget((w, st) => SetFill(w, st, "processed_food", Fixed.FromRatio(fillPercent, 100)), out _);
        Fixed before = Units(world, s, calm, "processed_food");
        Fixed gone = before * Fixed.FromRatio(replacedPercent, 100);
        Near(before - gone, Units(w2, s, shortWorld, "processed_food"), "processed food");
        Near(Units(world, s, calm, "staple_food") + gone, Units(w2, s, shortWorld, "staple_food"), "staple food");
    }

    [Fact]
    public void ShortElectricity_IsReplacedByFuel_At17BarrelsPerTenMWh()
    {
        var (calm, world) = Budget(null, out int s);
        var (shortWorld, w2) = Budget((w, st) => SetFill(w, st, "electricity", Fixed.FromRatio(80, 100)), out _);
        Fixed gone = Units(world, s, calm, "electricity") / 5;
        Near(Units(world, s, calm, "electricity") - gone, Units(w2, s, shortWorld, "electricity"), "electricity");
        Near(Units(world, s, calm, "refined_fuel") + gone * Fixed.FromRatio(17, 10), Units(w2, s, shortWorld, "refined_fuel"), "fuel");
    }

    [Fact]
    public void ShortCars_AreNotBought_AndTheMoneyStaysSaved()
    {
        var (calm, world) = Budget(null, out int s);
        var (shortWorld, w2) = Budget((w, st) => SetFill(w, st, "cars", Fixed.FromRatio(60, 100)), out _);
        int cars = Product("cars"), leisure = Product("leisure");
        Assert.True(shortWorld[cars] < calm[cars] * Fixed.FromRatio(61, 100) && shortWorld[cars] > calm[cars] * Fixed.FromRatio(59, 100));
        Assert.Equal(calm[leisure], shortWorld[leisure]); // nothing bought in their place
        Assert.True(w2.States.HouseholdCash[s] < world.States.HouseholdCash[s], "the purse got as much");
        Fixed deposits = Fixed.Zero, calmDeposits = Fixed.Zero;
        for (int i = world.States.PopStart[s]; i < world.States.PopStart[s] + world.States.PopCount[s]; i++)
        {
            deposits += w2.Pops.Deposits[i];
            calmDeposits += world.Pops.Deposits[i];
        }
        Assert.True(deposits > calmDeposits, "the money wasn't saved");
    }

    [Fact]
    public void WaitingHealthcare_IsPartlyReplacedByPharmaceuticals_WhenNotBoughtPrivately()
    {
        int health = Product("healthcare") - Data.FirstService, pharma = Product("pharmaceuticals");
        var (calm, _) = Budget(null, out int s);
        // Private care made very dear, so nobody goes private and the whole wait is replaced.
        var (waiting, w2) = Budget((w, st) =>
        {
            int r = st * Data.ServiceCount + health;
            w.Services.WaitingShare[r] = Fixed.One;
            w.Services.Price[r] *= 4;
        }, out _);
        Assert.True(w2.Services.ProvisionPublicShare[s * Data.ServiceCount + health] > Fixed.Zero, "pick a state with public healthcare");
        Assert.True(waiting[pharma] > calm[pharma], "no pharmaceuticals bought for the wait");
    }
}
