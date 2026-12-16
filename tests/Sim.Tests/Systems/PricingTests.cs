using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>Markup pricing (Phase 1 spec 9.3): unit cost, the markup terms, the 2% monthly limit and the starting equilibrium.</summary>
public class PricingTests
{
    private static readonly StaticData Data = TestData.Static;
    private static int Product(string id) => Array.IndexOf(Data.Products.Id, id);
    private static int Building(string id) => Array.IndexOf(Data.Buildings.Id, id);
    private static Fixed F(string text) => Sim.Scenario.FixedParser.TryParse(text, out var v, out _) ? v : throw new FormatException(text);

    private static SimState SmallWorld() => TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 200 });

    // ---- The formula ----

    [Fact]
    public void TargetPrice_AtNormalUtilisationAndStock_IsCostTimesOnePlusSectorMarkup()
    {
        // 100 money units a day for 50 units: 2 a unit, 20 a batch of 10; × 1.15.
        Assert.Equal(F("23"), Pricing.TargetPrice(F("0.15"), F("100"), F("50"), F("0.85"), F("30"), F("10"), Fixed.Zero, Fixed.Zero));
    }

    [Fact]
    public void TargetPrice_FullUtilisationAndNoStock_AddTenPointsEach()
    {
        // μ = 0.15 + 0.1 × 0.15 ÷ 0.15 + 0.1 × 30 ÷ 30 = 0.35.
        Assert.Equal(F("27"), Pricing.TargetPrice(F("0.15"), F("100"), F("50"), Fixed.One, Fixed.Zero, F("10"), Fixed.Zero, Fixed.Zero));
    }

    [Fact]
    public void TargetPrice_ProducerSubsidy_PassedOnByConcentration()
    {
        // 23 before the subsidy. A 15% subsidy in a competitive market (HHI 0): 23 ÷ 1.15 = 20.
        Assert.Equal(F("20"), Pricing.TargetPrice(F("0.15"), F("100"), F("50"), F("0.85"), F("30"), F("10"), F("0.15"), Fixed.Zero));
        // A monopolist (HHI 1) marks up 0.5 more (20 × 1.65 = 33) and passes on half the subsidy: 33 ÷ 1.075.
        Assert.Equal(F("33") / F("1.075"), Pricing.TargetPrice(F("0.15"), F("100"), F("50"), F("0.85"), F("30"), F("10"), F("0.15"), Fixed.One));
        Assert.Equal(F("0.5"), Pricing.PassThrough(Fixed.One));
        Assert.Equal(Fixed.One, Pricing.PassThrough(Fixed.Zero));
    }

    [Fact]
    public void MoveToward_MovesAtMostTwoPercent()
    {
        Fixed limit = F("0.02");
        Assert.Equal(F("102"), Pricing.MoveToward(F("100"), F("150"), limit));
        Assert.Equal(F("98"), Pricing.MoveToward(F("100"), F("50"), limit));
        Assert.Equal(F("101"), Pricing.MoveToward(F("100"), F("101"), limit));
    }

    // ---- Unit cost ----

    [Fact]
    public void LineCost_AtReferencePrices_MatchesRunEstablishment()
    {
        // The same recipe arithmetic two ways: output value − line costs, summed over a
        // building's lines, equals RunEstablishment's value at reference prices.
        var world = SmallWorld();
        for (int m = 0; m < world.Markets.Count; m++)
            world.Markets.Price[m] = Markets.ReferenceBatchPrice(world, m);
        Contracts.IndexAllToMarket(world);
        int buildings = Data.Buildings.Count, checkedCount = 0;
        for (int e = 0; e < world.Establishments.Count; e++)
        {
            Fixed u = Production.Utilisation(world, e);
            if (u <= Fixed.Zero)
                continue;
            int b = e % buildings;
            Fixed fromLines = Fixed.Zero;
            for (int l = Data.Buildings.LineStart[b]; l < Data.Buildings.LineStart[b] + Data.Buildings.LineCount[b]; l++)
                fromLines += -Production.LineCost(world, e, l, u, out _, out Fixed value) + value;
            Fixed whole = Production.RunEstablishment(world, e, u, Span<Fixed>.Empty);
            Assert.True(Fixed.Abs(whole - fromLines) <= Fixed.FromRaw(20), $"establishment {e}: {whole} vs {fromLines}");
            checkedCount++;
        }
        Assert.True(checkedCount > 1000);
    }

    // ---- The monthly job ----

    [Fact]
    public void DearerInput_RaisesTheAskByTwoPercentAMonth()
    {
        // Machinery makers use steel. Treble steel in every region: the target jumps well
        // above the ask, so each monthly run moves the ask up by exactly 2%.
        var world = SmallWorld();
        int steel = Product("steel"), machineryBuilding = Building("machinery_works");
        for (int r = 0; r < world.Regions.Count; r++)
            world.Markets.Price[r * Data.Products.Count + steel] *= 3;
        int corp = -1, row = -1;
        int lines = Data.Lines.Count, line = Data.Buildings.LineStart[machineryBuilding];
        for (int s = 0; s < world.States.Count && corp < 0; s++)
        {
            int e = s * Data.Buildings.Count + machineryBuilding;
            if (Production.Utilisation(world, e) > Fixed.Zero)
            {
                corp = world.Establishments.Owner[e * Sim.Core.Stores.EstablishmentStore.MaxOwners];
                row = s * lines + line;
            }
        }
        Assert.True(corp >= 0, "no active machinery works");
        Fixed ask = world.Establishments.Price[row];
        for (int month = 0; month < 3; month++)
        {
            Pricing.MonthlyCorporation(world, corp);
            ask += ask * F("0.02");
            Assert.Equal(ask, world.Establishments.Price[row]);
        }
    }

    [Fact]
    public void ProducerSubsidy_LowersTheAskAndWhatBuyersPay()
    {
        // A nation subsidises its machinery makers by 20%. Unsubsidised, an uncapped pricing round
        // leaves the asks where they are (the generator starts at equilibrium); subsidised, every
        // ask of that nation's machinery line falls by about 1 ÷ (1 + θ × 0.2), θ = 1 − 0.5 HHI, and after a day of trading
        // the regional market price buyers pay falls too.
        var world = SmallWorld();
        int machinery = Data.Lines.Output[Data.Buildings.LineStart[Building("machinery_works")]];
        int machineryBuilding = Building("machinery_works"), lines = Data.Lines.Count;
        int line = Data.Buildings.LineStart[machineryBuilding];
        int nation = -1, row = -1;
        for (int s = 0; s < world.States.Count && nation < 0; s++)
            if (Production.Utilisation(world, s * Data.Buildings.Count + machineryBuilding) > Fixed.Zero)
            {
                nation = world.States.Owner[s];
                row = s * lines + line;
            }
        Assert.True(nation >= 0, "no active machinery works");
        int corp = nation * Data.Buildings.Count + machineryBuilding;
        int market = world.States.Region[row / lines] * Data.Products.Count + machinery;
        Fixed ask = world.Establishments.Price[row];

        var other = TestWorldGenerator.Generate(Data, 5, new TestWorldConfig { ProvinceCount = 200 });
        world.Nations.SubsidyRate[Sim.Core.Stores.NationStore.SubsidyIndex(nation, machinery, Data.Products.Count, Sim.Core.Stores.SubsidyKind.Producer)] = F("0.2");
        Pricing.SetCorporationPrices(world, corp, capped: false);
        Pricing.SetCorporationPrices(other, corp, capped: false);
        Fixed subsidised = world.Establishments.Price[row];
        Fixed theta = Pricing.PassThrough(world.Scratch.MarketHhi[market]);
        Assert.True(Fixed.Abs(subsidised * (Fixed.One + theta * F("0.2")) - other.Establishments.Price[row]) * 1000 <= ask, $"{ask} → {subsidised}");

        SimTick.Run(world, ReadOnlySpan<Sim.Core.Commands.Command>.Empty);
        SimTick.Run(other, ReadOnlySpan<Sim.Core.Commands.Command>.Empty);
        Assert.True(world.Markets.Price[market] < other.Markets.Price[market],
            $"market price {world.Markets.Price[market]} not below {other.Markets.Price[market]}");
    }

    [Fact]
    public void Generator_StartsAtTheMarkupEquilibrium()
    {
        // One more uncapped round of pricing moves no ask by more than 0.1%.
        var world = SmallWorld();
        var before = (Fixed[])world.Establishments.Price.Clone();
        for (int c = 0; c < world.Corporations.Count; c++)
            Pricing.SetCorporationPrices(world, c, capped: false);
        int set = 0;
        for (int row = 0; row < before.Length; row++)
        {
            if (before[row] == Fixed.Zero)
                continue;
            set++;
            Fixed change = Fixed.Abs(world.Establishments.Price[row] - before[row]);
            Assert.True(change * 1000 <= before[row], $"row {row}: {before[row]} → {world.Establishments.Price[row]}");
        }
        Assert.True(set > 100, $"only {set} rows have an ask");
    }

    [Fact]
    public void OnlyMarkupLines_HaveAnAsk()
    {
        var world = SmallWorld();
        int lines = Data.Lines.Count;
        for (int row = 0; row < world.Establishments.LineRowCount; row++)
        {
            int product = Data.Lines.Output[row % lines];
            Assert.Equal(Data.Products.Pricing[product] == PricingRegime.Markup, world.Establishments.Price[row] != Fixed.Zero);
        }
    }

    [Fact]
    public void MeasureConcentration_CountsEachDomesticCorporationAsItsEquivalentFirms()
    {
        // SPEC-019: HHI = Σ share² ÷ N by capacity. Recomputed here from line capital for every
        // markup market; a nation alone in a region gives exactly 1/N.
        var world = SmallWorld();
        Pricing.MeasureConcentration(world);
        int lines = Data.Lines.Count, products = Data.Products.Count;
        var capacity = new Fixed[world.Regions.Count, world.NationCount, lines];
        var total = new Fixed[world.Regions.Count * products];
        for (int row = 0; row < world.Establishments.LineRowCount; row++)
        {
            int s = row / lines, line = row % lines, p = Data.Lines.Output[line];
            if (Data.Products.Pricing[p] != PricingRegime.Markup)
                continue;
            Fixed k = Pricing.LineCapital(world, row);
            capacity[world.States.Region[s], world.States.Owner[s], line] += k;
            total[world.States.Region[s] * products + p] += k;
        }
        var expected = new Fixed[world.Regions.Count * products];
        for (int r = 0; r < world.Regions.Count; r++)
            for (int n = 0; n < world.NationCount; n++)
                for (int line = 0; line < lines; line++)
                {
                    Fixed k = capacity[r, n, line];
                    if (k == Fixed.Zero)
                        continue;
                    int m = r * products + Data.Lines.Output[line];
                    Fixed share = k / total[m];
                    expected[m] += share * share / Data.Buildings.EquivalentFirms[Data.Lines.Building[line]];
                }
        int checkedMarkets = 0;
        for (int m = 0; m < expected.Length; m++)
        {
            Assert.Equal(expected[m], world.Scratch.MarketHhi[m]);
            if (expected[m] != Fixed.Zero)
                checkedMarkets++;
        }
        Assert.True(checkedMarkets > 0);
        int fab = Building("advanced_fab");
        Assert.Equal(3, Data.Buildings.EquivalentFirms[fab]);
    }
}
