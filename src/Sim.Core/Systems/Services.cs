using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// The services layer (Phase 1 spec 4.2), daily after the goods markets. Services can't be
    /// stored or shipped: each state's capacity in a category is what its service establishments
    /// delivered today (Production records it, with compute support), and it serves that day's
    /// demand from firms (recipe inputs, recorded by Production), the pops and the state (the
    /// stand-in buyer until M3 and M6, STOPGAP(SG-012)). Digital categories (business, finance,
    /// software; <c>products.csv</c>) can serve other states over telecoms, so within a region
    /// they clear as one pool (the 3% trade cost and other regions wait for M8, STOPGAP(SG-021)).
    /// <para>
    /// When demand exceeds capacity every buyer is served the same share (STOPGAP(SG-021): spec
    /// 4.2's mixed provision serves those who can afford it privately, which needs pops' budgets
    /// from M3). Buyers pay the state's price for what they're served: firms from their cash, the
    /// pops' private part and the state's public part from nowhere (SG-012). Providers are paid
    /// what was paid in their pool, by their share of its output. The price moves by the gap rule
    /// (k 0.5% a day, the spec's 15% a month applied daily) on the pool's demand and capacity,
    /// except where provision is fully public (administration), whose price is fixed. The public
    /// part's unserved share is the waiting share. Quality follows the spec's formula.
    /// </para>
    /// <para>
    /// STOPGAP(SG-021): the outcomes (death rate, education, productivity, WACC, retail, life
    /// satisfaction, build speed, admin capacity) wait for the systems they act on.
    /// </para>
    /// </summary>
    public static class Services
    {
        /// <summary>
        /// STOPGAP(SG-021): the staff education index in quality, 1 (the 2037 OECD average) until
        /// staffing tracks education in M3.
        /// </summary>
        public static readonly Fixed EducationIndex = Fixed.One;
        private static readonly Fixed MaxQuality = Fixed.FromRatio(3, 2);
        private static readonly Fixed StaffWeight = Fixed.FromRatio(5, 10);
        private static readonly Fixed EducationWeight = Fixed.FromRatio(3, 10);
        private static readonly Fixed ComputeWeight = Fixed.FromRatio(2, 10);

        /// <summary>
        /// The pool a service row clears in: the row itself, or for a digital category the
        /// region's pool, numbered after the state rows.
        /// </summary>
        public static int Pool(SimState state, int row)
        {
            var data = state.Data;
            int categories = data.ServiceCount;
            int stateId = row / categories, category = row - stateId * categories;
            return data.Products.IsDigital[data.FirstService + category]
                ? state.Services.Count + state.States.Region[stateId] * categories + category
                : row;
        }

        /// <summary>The share of demand a pool serves today: 1, or capacity ÷ demand when short.</summary>
        public static Fixed ServedShare(SimState state, int pool)
        {
            Fixed capacity = state.Scratch.PoolCapacity[pool], demand = state.Scratch.PoolDemand[pool];
            return demand <= capacity ? Fixed.One : capacity / demand;
        }

        /// <summary>Reference price of a category's batch (10 lots).</summary>
        public static Fixed ReferenceBatchPrice(StaticData data, int category) =>
            data.Products.ReferencePrice[data.FirstService + category] * data.Products.Batch[data.FirstService + category];

        /// <summary>The administration category, always fully public (spec 4.2), or -1 if the data has none.</summary>
        public static int AdministrationCategory(StaticData data)
        {
            int p = Array.IndexOf(data.Products.Id, "administration");
            return p < 0 ? -1 : p - data.FirstService;
        }

        /// <summary>The stand-in buyer's demand today: base × reference ÷ price.</summary>
        public static Fixed StandInDemand(SimState state, int row)
        {
            var services = state.Services;
            Fixed baseQty = services.StandInBase[row];
            if (baseQty == Fixed.Zero)
                return Fixed.Zero;
            int category = row % state.Data.ServiceCount;
            return Fixed.MulDiv(baseQty, ReferenceBatchPrice(state.Data, category), services.Price[row]);
        }

        public static void Daily(SimState state)
        {
            var data = state.Data;
            var services = state.Services;
            var scratch = state.Scratch;
            var lines = data.Lines;
            int categories = data.ServiceCount;
            int first = data.FirstService;
            int buildings = data.Buildings.Count;
            const int buyers = ServiceStore.Buyers;
            int pools = (state.States.Count + state.Regions.Count) * categories;

            Array.Clear(scratch.PoolCapacity, 0, pools);
            Array.Clear(scratch.PoolDemand, 0, pools);
            Array.Clear(scratch.PoolPaid, 0, pools);
            Array.Clear(scratch.PoolAutomation, 0, pools);
            Array.Clear(scratch.PoolOutputSoFar, 0, pools);
            Array.Clear(scratch.PoolPaidSoFar, 0, pools);
            Array.Clear(services.Capacity, 0, services.Count);
            Array.Clear(services.Demand, 0, services.Demand.Length);

            // Capacity: what the service lines delivered.
            for (int row = 0; row < scratch.ServiceOutput.Length; row++)
            {
                Fixed delivered = scratch.ServiceOutput[row];
                if (delivered == Fixed.Zero)
                    continue;
                int s = row / lines.Count;
                int r = s * categories + lines.Output[row - s * lines.Count] - first;
                services.Capacity[r] += delivered;
                int pool = Pool(state, r);
                scratch.PoolCapacity[pool] += delivered;
                scratch.PoolAutomation[pool] += scratch.ServiceAutomation[row];
            }

            // Demand: firms' orders (idle establishments order nothing), then the stand-in for the
            // pops (and none from the state yet).
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int rowStart = e / buildings * categories;
                for (int c = 0; c < categories; c++)
                    services.Demand[(rowStart + c) * buyers + (int)ServiceBuyer.Firms] += scratch.ServiceOrder[e * categories + c];
            }
            for (int r = 0; r < services.Count; r++)
            {
                Fixed standIn = StandInDemand(state, r);
                services.Demand[r * buyers + (int)ServiceBuyer.Pops] = standIn;
                scratch.PoolDemand[Pool(state, r)] += standIn + services.Demand[r * buyers + (int)ServiceBuyer.Firms]
                    + services.Demand[r * buyers + (int)ServiceBuyer.State];
            }

            // Firms pay for what they're served.
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int rowStart = e / buildings * categories;
                Fixed paid = Fixed.Zero;
                for (int c = 0; c < categories; c++)
                {
                    Fixed order = scratch.ServiceOrder[e * categories + c];
                    if (order == Fixed.Zero)
                        continue;
                    int r = rowStart + c;
                    int pool = Pool(state, r);
                    Fixed served = order * ServedShare(state, pool);
                    Fixed payment = Fixed.MulDiv(served, services.Price[r], data.Products.Batch[first + c]);
                    scratch.PoolPaid[pool] += payment;
                    paid += payment;
                }
                if (paid != Fixed.Zero)
                    Production.PayOwners(state, e, -paid);
            }

            // The pops and the state (stand-in, SG-012) pay too; waiting share.
            for (int r = 0; r < services.Count; r++)
            {
                int pool = Pool(state, r);
                Fixed share = ServedShare(state, pool);
                Fixed pops = services.Demand[r * buyers + (int)ServiceBuyer.Pops];
                Fixed others = pops + services.Demand[r * buyers + (int)ServiceBuyer.State];
                if (others != Fixed.Zero)
                    scratch.PoolPaid[pool] += Fixed.MulDiv(others * share, services.Price[r], data.Products.Batch[first + r % categories]);
                Fixed publicDemand = pops * services.ProvisionPublicShare[r] + services.Demand[r * buyers + (int)ServiceBuyer.State];
                services.WaitingShare[r] = publicDemand == Fixed.Zero ? Fixed.Zero : Fixed.One - share;
            }

            // Providers are paid their pool's takings by their share of its output.
            for (int row = 0; row < scratch.ServiceOutput.Length; row++)
            {
                Fixed delivered = scratch.ServiceOutput[row];
                if (delivered == Fixed.Zero)
                    continue;
                int s = row / lines.Count;
                int line = row - s * lines.Count;
                int pool = Pool(state, s * categories + lines.Output[line] - first);
                scratch.PoolOutputSoFar[pool] += delivered;
                Fixed upTo = Fixed.MulDiv(scratch.PoolOutputSoFar[pool], scratch.PoolPaid[pool], scratch.PoolCapacity[pool]);
                Fixed received = upTo - scratch.PoolPaidSoFar[pool];
                scratch.PoolPaidSoFar[pool] = upTo;
                if (received != Fixed.Zero)
                    Production.PayOwners(state, s * buildings + lines.Building[line], received);
            }

            // Price and quality.
            for (int r = 0; r < services.Count; r++)
            {
                int pool = Pool(state, r);
                int c = r % categories;
                Fixed capacity = scratch.PoolCapacity[pool], demand = scratch.PoolDemand[pool];
                if (services.ProvisionPublicShare[r] < Fixed.One)
                    services.Price[r] = Markets.GapRule(services.Price[r], ReferenceBatchPrice(data, c),
                        data.Products.DailyRate[first + c], capacity, demand);
                // Staff per user against the reference: capacity ÷ demand, the staff (with their
                // tools) delivering it per lot wanted (SG-021: an approximation of the spec's ratio).
                Fixed staffTerm = demand == Fixed.Zero ? MaxQuality : Fixed.Min(MaxQuality, capacity / demand);
                Fixed computeIndex = capacity == Fixed.Zero ? Fixed.Zero : Fixed.Min(Fixed.One, scratch.PoolAutomation[pool] / capacity);
                services.Quality[r] = Fixed.Clamp(StaffWeight * staffTerm + EducationWeight * EducationIndex + ComputeWeight * computeIndex,
                    Fixed.Zero, MaxQuality);
            }
        }
    }
}
