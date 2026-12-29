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
    /// When demand exceeds capacity, buyers who pay the price (firms, the private share of pops'
    /// use, and households' public use bought privately, SPEC-039) share the capacity first; the
    /// public part (pops' public share and the state) gets what is left, and its unserved share
    /// is the waiting share. Buyers pay the state's price for what they're served: firms from
    /// their cash, households from their purse, the public part from the nation's budget, the
    /// stand-in from nowhere (SG-012). Providers are paid what was paid in their pool, by their
    /// share of its output. The price moves by the gap rule (k 0.5% a day, the spec's 15% a month
    /// applied daily) on the pool's whole demand and capacity, except where provision is fully
    /// public (administration), whose price is fixed. Quality follows the spec's formula.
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
        private static readonly Fixed MaxComputeTerm = Fixed.FromInt(2);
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

        /// <summary>
        /// Quality (spec 4.2, SPEC-020 and SPEC-028): 0.5 × min(1.5, S ÷ S_ref) + 0.3 × E ÷ E_ref
        /// + 0.2 × min(2, C ÷ C_ref), within 0 to 1.5. S is providers' staff per head of the
        /// people in the pool's area; S_ref is the staff per head that delivering the category's
        /// <c>QualityRefUse</c> takes at the reference automation a_ref (the mean of the US's and
        /// Europe's 2037 base automation for its building, an OECD proxy). C ÷ C_ref is the pool's
        /// output-weighted automation ÷ a_ref, since compute bought per lot rises with automation.
        /// E ÷ E_ref is 1 for now (SG-021).
        /// </summary>
        public static Fixed Quality(SimState state, int category, Fixed staff, Fixed population, Fixed automation)
        {
            References(state.Data, category, out Fixed aRef, out Fixed refStaff, out Fixed refOutput);
            return Quality(staff, population, automation, aRef, refStaff, refOutput);
        }

        /// <summary>
        /// A category's references: a_ref, and S_ref as a ratio, staff per head = <paramref name="refStaff"/>
        /// ÷ <paramref name="refOutput"/> (staff per level at a_ref × use per head a year, over output
        /// per level a year).
        /// </summary>
        public static void References(StaticData data, int category, out Fixed aRef, out Fixed refStaff, out Fixed refOutput)
        {
            int line = ServiceLine(data, category);
            int g = data.Lines.GenerationStart[line];
            aRef = ReferenceAutomation(data, line);
            refStaff = Staffing.StaffPerLevel(data.Recipes, g, aRef) * data.Products.QualityRefUse[data.FirstService + category];
            refOutput = data.Recipes.OutputQty[g] * SimCalendar.TicksPerYear;
        }

        private static Fixed Quality(Fixed staff, Fixed population, Fixed automation, Fixed aRef, Fixed refStaff, Fixed refOutput)
        {
            Fixed staffTerm;
            if (population == Fixed.Zero)
                staffTerm = staff == Fixed.Zero ? Fixed.Zero : MaxQuality;
            else
                staffTerm = Fixed.Min(MaxQuality, Fixed.MulDiv(staff, refOutput, population * refStaff)); // (staff ÷ population) ÷ S_ref
            Fixed computeTerm = aRef == Fixed.Zero ? Fixed.One : Fixed.Min(MaxComputeTerm, automation / aRef);
            return Fixed.Clamp(StaffWeight * staffTerm + EducationWeight * EducationIndex + ComputeWeight * computeTerm, Fixed.Zero, MaxQuality);
        }

        /// <summary>The line that makes a service category (one per category).</summary>
        public static int ServiceLine(StaticData data, int category)
        {
            int product = data.FirstService + category;
            for (int line = 0; line < data.Lines.Count; line++)
                if (data.Lines.Output[line] == product)
                    return line;
            throw new InvalidOperationException($"no line makes {data.Products.Id[product]}");
        }

        /// <summary>a_ref: the mean of the US's and Europe's 2037 base automation for a line, the OECD proxy (SPEC-028).</summary>
        public static Fixed ReferenceAutomation(StaticData data, int line) =>
            (data.Lines.BaseAutomation2037[line * DataCounts.Majors + (int)Major.UnitedStates]
             + data.Lines.BaseAutomation2037[line * DataCounts.Majors + (int)Major.Europe]) / 2;

        /// <summary>
        /// The share of its demand a pool serves today to buyers who pay the price (firms and the
        /// private part of pops' use; SPEC-039 serves them first): 1, or capacity ÷ their demand
        /// when short.
        /// </summary>
        public static Fixed ServedShare(SimState state, int pool)
        {
            Fixed capacity = state.Scratch.PoolCapacity[pool];
            Fixed demand = state.Scratch.PoolDemand[pool] - state.Scratch.PoolPublicDemand[pool];
            return demand <= capacity ? Fixed.One : capacity / demand;
        }

        /// <summary>
        /// The share of the public part of a pool's demand served today (SPEC-039): what capacity
        /// the paying buyers leave, ÷ the public demand, at most 1.
        /// </summary>
        public static Fixed PublicServedShare(SimState state, int pool)
        {
            Fixed capacity = state.Scratch.PoolCapacity[pool], demand = state.Scratch.PoolDemand[pool];
            Fixed publicDemand = state.Scratch.PoolPublicDemand[pool];
            if (demand <= capacity)
                return Fixed.One;
            Fixed left = capacity - (demand - publicDemand);
            return left <= Fixed.Zero ? Fixed.Zero : left / publicDemand;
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
        /// <summary>
        /// Splits a row's pops' use (stand-in and households) into what is paid at the price and
        /// what is public (spec 7.7). The stand-in pays the private share; households pay the
        /// private share plus the part of their public use they buy privately this month
        /// (<c>States.HouseholdPrivateShare</c>, SPEC-039). Fully public categories have no paying part.
        /// </summary>
        public static void PopsParts(SimState state, int row, Fixed standIn, Fixed households,
            out Fixed standInPaying, out Fixed publicPart, out Fixed householdPaying)
        {
            Fixed publicShare = state.Services.ProvisionPublicShare[row];
            Fixed standInPublic = standIn * publicShare;
            Fixed householdPublic = households * publicShare;
            Fixed privately = state.States.HouseholdPrivateShare[row];
            if (privately != Fixed.Zero && householdPublic != Fixed.Zero)
                householdPublic -= householdPublic * privately;
            standInPaying = standIn - standInPublic;
            householdPaying = households - householdPublic;
            publicPart = standInPublic + householdPublic;
        }

        /// <summary>
        /// What the state's households use of the row's service today: their purse's value of
        /// use (<c>States.HouseholdDemand</c>) at today's price, in batches.
        /// </summary>
        public static Fixed HouseholdUse(SimState state, int row)
        {
            int categories = state.Data.ServiceCount;
            int product = state.Data.FirstService + row % categories;
            Fixed money = state.States.HouseholdDemand[row / categories * state.Data.Products.Count + product];
            return money == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(money, state.Data.Products.Batch[product], state.Services.Price[row]);
        }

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
            Array.Clear(scratch.PoolPublicDemand, 0, pools);
            Array.Clear(scratch.PoolPaid, 0, pools);
            Array.Clear(scratch.PublicServicesPaid, 0, scratch.PublicServicesPaid.Length);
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
                Fixed standIn = StandInDemand(state, r), households = HouseholdUse(state, r);
                services.Demand[r * buyers + (int)ServiceBuyer.Pops] = standIn + households;
                Fixed stateBuyer = services.Demand[r * buyers + (int)ServiceBuyer.State];
                int pool = Pool(state, r);
                scratch.PoolDemand[pool] += standIn + households + services.Demand[r * buyers + (int)ServiceBuyer.Firms] + stateBuyer;
                PopsParts(state, r, standIn, households, out _, out Fixed publicPart, out _);
                scratch.PoolPublicDemand[pool] += publicPart + stateBuyer;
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

            // The pops and the state (stand-in, SG-012) pay too; waiting share. The paying part of
            // pops' use is served at ServedShare, the public part (and the state buyer) at
            // PublicServedShare (SPEC-039).
            for (int r = 0; r < services.Count; r++)
            {
                int pool = Pool(state, r);
                Fixed paying = ServedShare(state, pool), serving = PublicServedShare(state, pool);
                Fixed price = services.Price[r], batch = data.Products.Batch[first + r % categories];
                Fixed standIn = StandInDemand(state, r);
                Fixed householdUse = HouseholdUse(state, r);
                PopsParts(state, r, standIn, householdUse, out Fixed standInPaying, out Fixed publicPart, out Fixed householdPaying);
                Fixed stateBuyer = services.Demand[r * buyers + (int)ServiceBuyer.State];
                // The public part of pops' use is the state's bill (7.7); households pay their
                // paying part from their purse (3.3a); the stand-in's paying part and the stand-in
                // state buyer are still paid from nowhere (SG-012).
                Fixed paidByState = publicPart == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(publicPart * serving, price, batch);
                Fixed households = householdPaying == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(householdPaying * paying, price, batch);
                Fixed fromNowhere = (standInPaying == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(standInPaying * paying, price, batch))
                    + (stateBuyer == Fixed.Zero ? Fixed.Zero : Fixed.MulDiv(stateBuyer * serving, price, batch));
                scratch.PoolPaid[pool] += paidByState + households + fromNowhere;
                scratch.PublicServicesPaid[state.States.Owner[r / categories]] += paidByState;
                state.States.HouseholdCash[r / categories] -= households;
                scratch.MoneyFromNowhere[0] += fromNowhere;
                Fixed publicDemand = publicPart + stateBuyer;
                services.WaitingShare[r] = publicDemand == Fixed.Zero ? Fixed.Zero : Fixed.One - serving;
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

            // Quality's inputs: providers' staff and the people they serve, per pool.
            Array.Clear(scratch.PoolStaff, 0, pools);
            Array.Clear(scratch.PoolPopulation, 0, pools);
            for (int a = 0; a < scratch.ActiveCount; a++)
            {
                int e = scratch.Active[a];
                int b = e % buildings;
                int output = lines.Output[data.Buildings.LineStart[b]];
                if (data.Products.Kind[output] != ProductKind.Service)
                    continue;
                long staff = 0;
                for (int o = 0; o < DataCounts.Occupations; o++)
                    staff += state.Establishments.Staff[e * DataCounts.Occupations + o];
                scratch.PoolStaff[Pool(state, e / buildings * categories + output - first)] += Fixed.FromInt(staff);
            }
            for (int s = 0; s < state.States.Count; s++)
            {
                long people = 0;
                int popEnd = state.States.PopStart[s] + state.States.PopCount[s];
                for (int i = state.States.PopStart[s]; i < popEnd; i++)
                    people += state.Pops.Size[i];
                Fixed population = Fixed.FromInt(people);
                for (int c = 0; c < categories; c++)
                    scratch.PoolPopulation[Pool(state, s * categories + c)] += population;
            }

            // Price and quality.
            Span<Fixed> aRefs = stackalloc Fixed[categories], refStaffs = stackalloc Fixed[categories], refOutputs = stackalloc Fixed[categories];
            for (int c = 0; c < categories; c++)
                References(data, c, out aRefs[c], out refStaffs[c], out refOutputs[c]);
            for (int r = 0; r < services.Count; r++)
            {
                int pool = Pool(state, r);
                int c = r % categories;
                Fixed capacity = scratch.PoolCapacity[pool], demand = scratch.PoolDemand[pool];
                if (services.ProvisionPublicShare[r] < Fixed.One)
                    services.Price[r] = Markets.GapRule(services.Price[r], ReferenceBatchPrice(data, c),
                        data.Products.DailyRate[first + c], capacity, demand);
                services.Quality[r] = Quality(scratch.PoolStaff[pool], scratch.PoolPopulation[pool],
                    capacity == Fixed.Zero ? Fixed.Zero : scratch.PoolAutomation[pool] / capacity, aRefs[c], refStaffs[c], refOutputs[c]);
            }
        }
    }
}
