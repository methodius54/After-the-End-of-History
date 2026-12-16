using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Tests;

/// <summary>
/// M2's exit check (docs/phase1-plan.md): every unit of a good produced is consumed, stored,
/// written off or taken by the stand-in buyer (nothing is in transit yet: no lead times or
/// trade routes until later milestones), and no price leaves 0.2–5× reference. The gap rule's
/// response to a supply shock is <c>MarketsTests.SupplyShock_RaisesTheWorldPriceAndTheRegionsBasis</c>;
/// the clearing cost is Bench's.
/// </summary>
public class M2ExitTests
{
    [Fact]
    public void EveryUnitOfEveryGood_IsAccountedFor_EveryDay()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        AssertConserved(state, 90, _ => Array.Empty<Command>());
    }

    [Fact]
    public void EveryUnitOfEveryGood_IsAccountedFor_UnderCapsFloorsAndSubsidies()
    {
        // Policies that move units around: a binding grain cap (with its sub-market and import
        // fade), a grain intervention floor in another nation buying into its stockpile out of a
        // glutted market, a steel deficiency floor, and subsidies.
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        int grain = TestCommands.Product("grain"), steel = TestCommands.Product("steel"), products = TestData.Static.Products.Count;
        for (int r = 0; r < state.Regions.Count; r++)
            state.Markets.StandInBase[r * products + grain] /= 2;
        Fixed Reference(int p) => TestData.Static.Products.ReferencePrice[p] * TestData.Static.Products.Batch[p];
        var day0 = new[]
        {
            Command.SetPriceCap(0, 0, 0, grain, Reference(grain) * Fixed.FromRatio(6, 10)),
            Command.SetSubsidy(0, 0, 1, steel, SubsidyKind.Producer, Fixed.FromRatio(2, 10)),
            Command.SetPriceFloor(0, 1, 0, grain, Reference(grain) * Fixed.FromRatio(15, 10), FloorMode.Intervention),
            Command.SetPriceFloor(0, 1, 1, steel, Reference(steel) * 2, FloorMode.Deficiency),
        };
        AssertConserved(state, 90, t => t == 0 ? day0 : Array.Empty<Command>());
        Fixed stockpiled = Fixed.Zero;
        for (int i = 0; i < state.Nations.Stockpile.Length; i++)
            stockpiled += state.Nations.Stockpile[i];
        Assert.True(stockpiled > Fixed.Zero, "the floors stockpiled nothing, so the test didn't exercise them");
    }

    private static void AssertConserved(SimState state, int days, Func<int, Command[]> commands)
    {
        var data = state.Data;
        int products = data.Products.Count;
        var before = new Fixed[products];
        var after = new Fixed[products];
        state.Scratch.CountUnits = true;
        for (int t = 0; t < days; t++)
        {
            Stocks(state, before);
            SimTick.Run(state, commands(t));
            Stocks(state, after);
            var scratch = state.Scratch;
            var standIn = new Fixed[products];
            for (int m = 0; m < state.Markets.RegionalCount; m++)
                standIn[m % products] += scratch.MarketSold[m] - scratch.MarketBought[m];
            for (int p = 0; p < products; p++)
            {
                if (!IsStoredGood(data, p))
                    continue;
                Fixed expected = before[p] + scratch.UnitsMade[p] - scratch.UnitsUsed[p] - scratch.UnitsWrittenOff[p] - standIn[p];
                // Fixed-point rounding: a raw unit or two per establishment row at most.
                Fixed tolerance = Fixed.FromRaw(state.Establishments.LineRowCount * 4L);
                Assert.True(Fixed.Abs(after[p] - expected) <= tolerance,
                    $"day {t}, {data.Products.Id[p]}: stocks {after[p]}, expected {expected} (before {before[p]}, made {scratch.UnitsMade[p]}, used {scratch.UnitsUsed[p]}, written off {scratch.UnitsWrittenOff[p]}, stand-in {standIn[p]})");
                Assert.True(standIn[p] >= -tolerance, $"day {t}, {data.Products.Id[p]}: the stand-in took {standIn[p]}");
            }
            Assert.Null(SimStateLayout.FindProblem(state)); // prices within 0.2–5× reference, stocks non-negative
        }
    }

    private static bool IsStoredGood(StaticData data, int p) =>
        data.Products.Kind[p] == ProductKind.Good && data.Products.Pricing[p] != PricingRegime.Rent;

    /// <summary>Every unit held per product: sellers' output stock, buyers' input stock, nations' stockpiles.</summary>
    private static void Stocks(SimState state, Fixed[] total)
    {
        var data = state.Data;
        int lines = data.Lines.Count, products = data.Products.Count;
        var slots = data.StockSlots;
        Array.Clear(total);
        for (int row = 0; row < state.Establishments.LineRowCount; row++)
            total[data.Lines.Output[row % lines]] += state.Establishments.OutputStock[row];
        for (int row = 0; row < state.Establishments.InputStock.Length; row++)
            total[slots.SlotProduct[row % slots.TotalSlots]] += state.Establishments.InputStock[row];
        for (int i = 0; i < state.Nations.Stockpile.Length; i++)
            total[i % products] += state.Nations.Stockpile[i];
    }
}
