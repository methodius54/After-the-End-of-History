using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Stores;

namespace Sim.Tests;

/// <summary>
/// The M3 money invariant (docs/phase1-plan.md): every day, pops' deposits + corporations' cash +
/// nations' budgets + the household purses change only by the money that entered from nowhere (the stand-in buyer,
/// SG-012). Wages, payouts, taxes, benefits, pensions, subsidies and the public share of
/// services all move money between accounts.
/// </summary>
public class MoneyInvariantTests
{
    private static Fixed Total(SimState state)
    {
        Fixed total = Fixed.Zero;
        foreach (Fixed cash in state.Corporations.Cash)
            total += cash;
        foreach (Fixed deposits in state.Pops.Deposits)
            total += deposits;
        foreach (Fixed budget in state.Nations.Budget)
            total += budget;
        foreach (Fixed cash in state.States.HouseholdCash)
            total += cash;
        return total;
    }

    private static void RunAndCheck(SimState state, int days, Command[]? first = null)
    {
        for (int day = 0; day < days; day++)
        {
            Fixed before = Total(state);
            SimTick.Run(state, day == 0 && first != null ? first : System.Array.Empty<Command>());
            Fixed change = Total(state) - before;
            Assert.True(change == state.Scratch.MoneyFromNowhere[0],
                $"day {day}: money changed by {change}, but {state.Scratch.MoneyFromNowhere[0]} came from nowhere");
        }
    }

    [Fact]
    public void Money_OnlyMovesBetweenAccounts_ForAYear()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        RunAndCheck(state, SimCalendar.TicksPerYear);
    }

    [Theory]
    [InlineData(SubsidyKind.Producer, "steel")]
    [InlineData(SubsidyKind.ConsumerFirms, "steel")]
    [InlineData(SubsidyKind.ConsumerPops, "processed_food")] // charged to the budget since 3.3a
    public void Subsidies_ArePaidFromTheBudget(SubsidyKind kind, string product)
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037, new TestWorldConfig { ProvinceCount = 300 });
        var command = Command.SetSubsidy(0, 0, 0, TestCommands.Product(product), kind, Fixed.FromRatio(1, 5));
        RunAndCheck(state, 60, new[] { command });
        Fixed cost = Fixed.Zero;
        foreach (Fixed c in state.Nations.PolicyCost)
            cost += c;
        Assert.True(cost > Fixed.Zero, "the subsidy cost nothing");
    }
}
