using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Books each nation's day into its budget balance (plan step 3.2, D5), daily after Incomes:
    /// payroll and income tax in; benefits and pensions (from Incomes), the public share of
    /// services (from Services), subsidies (producer, firm and pops) and price floors (from
    /// Markets) out. The balance may
    /// go negative: there are no government bonds until M4.
    /// <para>
    /// The consumer subsidy for pops is charged too since 3.3a: its rate of what the pops' part of
    /// the stand-in buyer paid (households and the stand-in's remainder alike, STOPGAP(SG-012)).
    /// STOPGAP(SG-022): the stockpile's storage cost is charged but paid to no one, a small sink,
    /// until storage is bought as a service.
    /// </para>
    /// <para>No allocation; one pass over the nations' policy cost rows.</para>
    /// </summary>
    public static class NationBudgets
    {
        public static void Daily(SimState state)
        {
            var nations = state.Nations;
            var scratch = state.Scratch;
            int products = state.Data.Products.Count;
            for (int n = 0; n < state.NationCount; n++)
            {
                Fixed balance = scratch.PayrollTaxPaid[n] + scratch.IncomeTaxPaid[n]
                    - scratch.BenefitsPaid[n] - scratch.PensionsPaid[n] - scratch.PublicServicesPaid[n];
                for (int p = 0; p < products; p++)
                {
                    int k = NationStore.SubsidyIndex(n, p, products, SubsidyKind.Producer);
                    balance -= nations.PolicyCost[k];
                    balance -= nations.PolicyCost[NationStore.SubsidyIndex(n, p, products, SubsidyKind.ConsumerFirms)];
                    balance -= nations.PolicyCost[NationStore.SubsidyIndex(n, p, products, SubsidyKind.ConsumerPops)];
                    balance -= nations.FloorCost[n * products + p];
                }
                nations.Budget[n] += balance;
            }
        }
    }
}
