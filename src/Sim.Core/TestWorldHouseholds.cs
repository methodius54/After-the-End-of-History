using System.IO;
using Sim.Core.Data;
using Sim.Core.Persistence;
using Sim.Core.Systems;

namespace Sim.Core
{
    /// <summary>
    /// The test world's households at the start (plan step 3.3a). STOPGAP(SG-025): part of the
    /// test world's calibration, until the real start state (SPEC-016).
    /// </summary>
    public static partial class TestWorldGenerator
    {
        /// <summary>Months of income pops start with in deposits (*estimate*; US household deposits are about 10 months of disposable income).</summary>
        private const int StartingDepositMonths = 6;

        /// <summary>
        /// Starts the pops spending, after <see cref="HouseholdSizingPasses"/> passes that grow
        /// producers to the households' demand: each pop's income is what it would receive on the first day
        /// (one day of production, markets, services and incomes run on a copy of the world, so
        /// wages, the profit payout, taxes, benefits and pensions come out exactly as the sim pays
        /// them), at a yearly rate; deposits start at <see cref="StartingDepositMonths"/> of it;
        /// every state budgets its first month, durables at their targets (<see cref="Spending.MonthlyState(SimState, int)"/>). Then the
        /// stand-in buyer (SG-012) loses what the households now buy, so every market starts where
        /// it was: the stand-in keeps only the rest (the state, investment and exports, until their
        /// systems), and where households want more than the stand-in took, the market starts short.
        /// </summary>
        private static void SeedHouseholds(SimState state)
        {
            int count = state.Data.Products.Count;
            var regional = new Fixed[state.Regions.Count * count];
            var local = new Fixed[state.States.Count * count];
            for (int pass = 0; pass < HouseholdSizingPasses; pass++)
            {
                SeedBudgets(state);
                HouseholdQuantities(state, regional, local);
                // The calibration's settling pass (Calibrate), on the real demand.
                BalanceRegionalSupply(state, regional);
                BalanceLocalSupply(state, local);
                ShrinkRegionalSurplus(state, regional);
                if (pass < HouseholdSizingPasses - 1)
                    FillToTargetJobs(state); // filler gives way to what households buy; not on the last pass, so nothing grows after balancing
                MatchOccupations(state);
                for (int s = 0; s < state.States.Count; s++)
                    Staffing.FillAtOnce(state, s);
                StartUnemployed(state);
                InitialiseMarkets(state);
                InitialiseServices(state);
                StartAtMarkupEquilibrium(state);
            }
            SeedBudgets(state);
            ShrinkStandIn(state);
        }

        /// <summary>
        /// Passes that grow producers to what the households buy at the start. The calibration
        /// (<see cref="Calibrate"/>) sizes them to its own estimate of household spending (gross
        /// wages at reference prices); the pops' real budgets differ (taxes, benefits, pensions,
        /// the wealth effect, public provision, starting markups), by up to 17% for telecoms.
        /// </summary>
        private const int HouseholdSizingPasses = 4;

        /// <summary>
        /// Each pop's starting income, deposits and first month's budget, with the purses empty
        /// and the stand-in whole: see <see cref="SeedHouseholds"/>.
        /// </summary>
        private static void SeedBudgets(SimState state)
        {
            var pops = state.Pops;
            System.Array.Clear(state.States.HouseholdDemand, 0, state.States.HouseholdDemand.Length);
            System.Array.Clear(state.States.HouseholdCash, 0, state.States.HouseholdCash.Length);
            System.Array.Clear(pops.Contribution, 0, pops.Contribution.Length);
            System.Array.Clear(pops.Deposits, 0, pops.Deposits.Length);
            SimState copy;
            using (var stream = new MemoryStream())
            {
                SaveGame.Write(state, stream);
                stream.Position = 0;
                copy = SaveGame.Read(state.Data, stream);
            }
            Production.Daily(copy);
            Markets.Daily(copy);
            Services.Daily(copy);
            Incomes.Daily(copy);

            // Deposits were cleared before the copy, so the copy's are one day's receipts.
            for (int i = 0; i < pops.Count; i++)
            {
                Fixed income = copy.Pops.Deposits[i] * SimCalendar.TicksPerYear;
                pops.Income[i] = income;
                pops.Deposits[i] = income * StartingDepositMonths / 12;
            }
            for (int s = 0; s < state.States.Count; s++)
                Spending.MonthlyState(state, s, durablesAtTarget: true);
        }

        /// <summary>
        /// The households' first-month demand a day in units, region × product for the products
        /// sized region-wide (<see cref="IsRegionalProduct"/>) and state × product for the rest.
        /// </summary>
        private static void HouseholdQuantities(SimState state, Fixed[] regional, Fixed[] local)
        {
            var products = state.Data.Products;
            int count = products.Count;
            System.Array.Clear(regional, 0, regional.Length);
            System.Array.Clear(local, 0, local.Length);
            System.Span<Fixed> unitPrice = stackalloc Fixed[count];
            System.Span<Fixed> payShare = stackalloc Fixed[count];
            for (int s = 0; s < state.States.Count; s++)
            {
                Spending.Prices(state, s, unitPrice, payShare);
                int r = state.States.Region[s];
                for (int p = 0; p < count; p++)
                {
                    Fixed money = state.States.HouseholdDemand[s * count + p];
                    if (money == Fixed.Zero)
                        continue;
                    Fixed units = money / unitPrice[p];
                    if (IsRegionalProduct(products, p))
                        regional[r * count + p] += units;
                    else
                        local[s * count + p] += units;
                }
            }
        }

        /// <summary>Takes the households' first-month demand out of the stand-in's base, at reference price.</summary>
        private static void ShrinkStandIn(SimState state)
        {
            var data = state.Data;
            var products = data.Products;
            var markets = state.Markets;
            var services = state.Services;
            int count = products.Count;
            var regionalBase = new Fixed[markets.Count];
            for (int s = 0; s < state.States.Count; s++)
            {
                for (int p = 0; p < count; p++)
                {
                    Fixed money = state.States.HouseholdDemand[s * count + p];
                    if (money == Fixed.Zero)
                        continue;
                    if (products.Kind[p] == ProductKind.Service)
                    {
                        int r = s * data.ServiceCount + p - data.FirstService;
                        Fixed take = Fixed.MulDiv(money, products.Batch[p], Services.ReferenceBatchPrice(data, p - data.FirstService));
                        services.StandInBase[r] = Fixed.Max(Fixed.Zero, services.StandInBase[r] - take);
                        continue;
                    }
                    int m = Markets.OutputMarket(state, s, p);
                    if (m >= 0)
                        regionalBase[m] += Fixed.MulDiv(money, products.Batch[p], Markets.ReferenceBatchPrice(state, m));
                }
            }
            for (int m = 0; m < markets.Count; m++)
                if (regionalBase[m] != Fixed.Zero)
                    markets.StandInBase[m] = Fixed.Max(Fixed.Zero, markets.StandInBase[m] - regionalBase[m]);
        }
    }
}
