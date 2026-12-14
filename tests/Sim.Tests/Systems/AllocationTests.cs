using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>Who gets a good in short supply (Phase 1 spec 9.7, SPEC-018): nations pro rata, then each nation's regime.</summary>
public class AllocationTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Building(string id) => Array.IndexOf(Data.Buildings.Id, id);
    private static int Line(string id) => Array.IndexOf(Data.Lines.Id, id);
    private static Fixed F(string text) => Sim.Scenario.FixedParser.TryParse(text, out var v, out _) ? v : throw new FormatException(text);

    /// <summary>
    /// A small world with every offer, order and stand-in cleared, and a gas market in the
    /// region of state 0 with one seller (a gas field in state A) and two buyers: a gas power
    /// plant in state A and a fertiliser plant in state B, both in that region.
    /// </summary>
    private sealed class GasMarket
    {
        public readonly SimState World = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 40 });
        public readonly int Market, Seller, PowerPlant, Fertiliser, StateA, StateB;

        public GasMarket()
        {
            Array.Clear(World.Scratch.Offer);
            Array.Clear(World.Scratch.Order);
            TestScratch.MarkAllActive(World);
            Array.Clear(World.Markets.Supply);
            Array.Clear(World.Markets.Demand);
            Array.Clear(World.Markets.StandInBase);
            StateA = 0;
            StateB = Enumerable.Range(1, World.States.Count - 1).First(s => World.States.Region[s] == World.States.Region[0]);
            int gas = Product("natural_gas");
            Market = Markets.RegionalMarket(World, StateA, gas);
            Seller = StateA * Data.Lines.Count + Line("gas_field/main");
            PowerPlant = StockRow(StateA, "power_plant", gas);
            Fertiliser = StockRow(StateB, "fertiliser_plant", gas);
        }

        private int StockRow(int stateId, string building, int product)
        {
            var slots = Data.StockSlots;
            int b = Building(building);
            int slot = Array.IndexOf(slots.SlotProduct, product, slots.BuildingStart[b]); // absolute index
            return stateId * slots.TotalSlots + slot;
        }

        public void Owners(int nationA, int nationB, AllocationRegime regimeA, AllocationRegime regimeB)
        {
            World.States.Owner[StateA] = nationA;
            World.States.Owner[StateB] = nationB;
            World.Nations.Regime[nationA] = regimeA;
            World.Nations.Regime[nationB] = regimeB;
            int buildings = Data.Buildings.Count, power = Building("power_plant");
            World.Nations.Priority[nationA * buildings + power] = 1;
            World.Nations.Priority[nationB * buildings + power] = 1;
        }

        public void Offer(string qty)
        {
            World.Scratch.Offer[Seller] = F(qty);
            World.Establishments.OutputStock[Seller] = F(qty);
            World.Markets.Supply[Market] += F(qty);
        }

        public void Order(int row, string qty)
        {
            World.Scratch.Order[row] = F(qty);
            World.Establishments.InputStock[row] = Fixed.Zero;
            World.Markets.Demand[Market] += F(qty);
        }

        public Fixed Bought(int row) => World.Establishments.InputStock[row];
    }

    [Fact]
    public void StateGuided_ServesThePriorityListFirst()
    {
        // 120 offered, 100 asked by each. Contracts first (30% of gas orders): 30 each. The
        // other 60 goes to the priority list first: the power plant's 70 of spot gets all 60.
        var g = new GasMarket();
        g.Owners(2, 2, AllocationRegime.StateGuided, AllocationRegime.StateGuided); // China
        g.Offer("120");
        g.Order(g.PowerPlant, "100");
        g.Order(g.Fertiliser, "100");
        Markets.Daily(g.World);
        Assert.Equal(F("90"), g.Bought(g.PowerPlant));
        Assert.Equal(F("30"), g.Bought(g.Fertiliser));
    }

    [Fact]
    public void MarketRegime_SharesOneRatio_PriorityListOrNot()
    {
        var g = new GasMarket();
        g.Owners(0, 0, AllocationRegime.Market, AllocationRegime.Market); // the US
        g.Offer("120");
        g.Order(g.PowerPlant, "100");
        g.Order(g.Fertiliser, "100");
        Markets.Daily(g.World);
        Assert.Equal(F("60"), g.Bought(g.PowerPlant));
        Assert.Equal(F("60"), g.Bought(g.Fertiliser));
    }

    [Fact]
    public void TwoNations_ShareProRata_ThenEachUsesItsOwnRegime()
    {
        // 200 for 400 of demand: nation A (100 asked) gets 50, nation B (300 asked) 150. A is
        // state-guided, but its only buyer is a power plant either way.
        var g = new GasMarket();
        g.Owners(2, 0, AllocationRegime.StateGuided, AllocationRegime.Market);
        g.Offer("200");
        g.Order(g.PowerPlant, "100");
        g.Order(g.Fertiliser, "300");
        Markets.Daily(g.World);
        Assert.Equal(F("50"), g.Bought(g.PowerPlant));
        Assert.Equal(F("150"), g.Bought(g.Fertiliser));
    }

    [Fact]
    public void StandIn_IsOneMoreBucket_AndTakesTheRemainder()
    {
        // 100 offered; the power plant asks 100 (30 under contract) and the stand-in 100.
        // Contracts first, then the other 70 split by spot demand, 70 : 100. Nothing is lost:
        // the seller sells all 100 and the stand-in takes the rest.
        var g = new GasMarket();
        g.Owners(0, 0, AllocationRegime.Market, AllocationRegime.Market);
        g.World.Markets.StandInBase[g.Market] = F("100"); // at reference price: 100 a day
        g.Offer("100");
        g.Order(g.PowerPlant, "100");
        Markets.Daily(g.World);
        Assert.Equal(F("30") + Fixed.MulDiv(F("70"), F("70"), F("170")), g.Bought(g.PowerPlant));
        Assert.Equal(Fixed.Zero, g.World.Establishments.OutputStock[g.Seller]);
        int classes = MarketStore.BuyerClasses;
        Assert.Equal(F("70"), g.World.Markets.DemandByClass[g.Market * classes + (int)BuyerClass.FirmSpot]);
        Assert.Equal(F("30"), g.World.Markets.DemandByClass[g.Market * classes + (int)BuyerClass.Contract]);
        Assert.Equal(F("100"), g.World.Markets.DemandByClass[g.Market * classes + (int)BuyerClass.Pops]);
        Assert.Equal(F("200"), g.World.Markets.Demand[g.Market]);
    }

    [Fact]
    public void Shortages_HandOutNoMoreThanSupply_ToTheLastUnit()
    {
        // 100 for 300 of demand (two plants and the stand-in, 100 each). Contracts take 30 + 30;
        // the other 40 splits by spot demand 70 : 70 : 100, so the stand-in keeps at least
        // 40 × 100 ÷ 240 = 16.6666, and each plant gets 30 + 11.6666 (give or take truncation).
        var g = new GasMarket();
        g.Owners(2, 0, AllocationRegime.StateGuided, AllocationRegime.Market);
        g.World.Markets.StandInBase[g.Market] = F("100");
        g.Offer("100");
        g.Order(g.PowerPlant, "100");
        g.Order(g.Fertiliser, "100");
        Markets.Daily(g.World);
        Fixed toFirms = g.Bought(g.PowerPlant) + g.Bought(g.Fertiliser);
        Assert.True(toFirms <= F("100"));
        Assert.True(F("100") - toFirms >= F("16.6666"), $"the stand-in's remainder is {F("100") - toFirms}");
        Assert.True(Fixed.Abs(g.Bought(g.PowerPlant) - F("41.6666")) <= Fixed.FromRaw(1), $"the plant got {g.Bought(g.PowerPlant)}");
    }

    // ---- Contracts (M2.2b) ----

    [Fact]
    public void Contracts_AreServedBeforeSpot()
    {
        // Gas is a commodity: 30% of an order is contracted. 100 offered; the power plant asks
        // 100 (30 contract, 70 spot) and the stand-in 100. Contracts first: 30. The other 70
        // splits by spot demand, 70 : 100, so the plant gets 30 + 70 × 70 ÷ 170.
        var g = new GasMarket();
        g.Owners(0, 0, AllocationRegime.Market, AllocationRegime.Market);
        g.World.Markets.StandInBase[g.Market] = F("100");
        g.Offer("100");
        g.Order(g.PowerPlant, "100");
        Markets.Daily(g.World);
        Assert.Equal(F("30") + Fixed.MulDiv(F("70"), F("70"), F("170")), g.Bought(g.PowerPlant));
        Assert.Equal(F("30"), g.World.Markets.DemandByClass[g.Market * MarketStore.BuyerClasses + (int)BuyerClass.Contract]);
    }

    [Fact]
    public void ContractPart_IsPaidAtTheContractPrice()
    {
        // Plenty of gas at a market price of 2 a batch, with the plant's contract at 1: it pays
        // 30 × 1 + 70 × 2 batches' worth.
        var g = new GasMarket();
        g.Owners(0, 0, AllocationRegime.Market, AllocationRegime.Market);
        g.World.Markets.Price[g.Market] = F("2");
        g.World.Establishments.ContractPrice[g.PowerPlant] = F("1");
        g.Offer("200");
        g.Order(g.PowerPlant, "100");
        var est = g.World.Establishments;
        int e = g.StateA * Data.Buildings.Count + Building("power_plant");
        int owner = est.Owner[e * EstablishmentStore.MaxOwners];
        int sellerOwner = est.Owner[(g.StateA * Data.Buildings.Count + Building("gas_field")) * EstablishmentStore.MaxOwners];
        Fixed before = g.World.Corporations.Cash[owner];
        Markets.Daily(g.World);
        Fixed batch = Data.Products.Batch[Product("natural_gas")];
        Fixed expected = Fixed.MulDiv(F("30"), F("1"), batch) + Fixed.MulDiv(F("70"), F("2"), batch);
        if (owner != sellerOwner)
            Assert.Equal(before - expected, g.World.Corporations.Cash[owner]);
    }

    [Fact]
    public void Settlement_SellersReceiveExactlyWhatBuyersPay()
    {
        // No stand-in: money only moves between corporations, so their total is unchanged, to
        // the last unit, short or not.
        foreach (string supply in new[] { "77.7777", "400" })
        {
            var g = new GasMarket();
            g.Owners(2, 0, AllocationRegime.StateGuided, AllocationRegime.Market);
            g.World.Establishments.ContractPrice[g.PowerPlant] = Markets.ReferenceBatchPrice(g.World, g.Market) * F("0.8");
            g.Offer(supply);
            g.Order(g.PowerPlant, "123.4567");
            g.Order(g.Fertiliser, "98.7654");
            Fixed before = Fixed.Zero;
            foreach (var c in g.World.Corporations.Cash)
                before += c;
            Markets.Daily(g.World);
            Fixed after = Fixed.Zero;
            foreach (var c in g.World.Corporations.Cash)
                after += c;
            Assert.Equal(before, after);
        }
    }

    [Fact]
    public void ContractPrice_MovesAThirdOfTheWayEachMonth()
    {
        var g = new GasMarket();
        g.World.Markets.Price[g.Market] = F("40");
        g.World.Establishments.ContractPrice[g.PowerPlant] = F("10");
        Contracts.MonthlyState(g.World, g.StateA);
        Assert.Equal(F("20"), g.World.Establishments.ContractPrice[g.PowerPlant]);
    }
}
