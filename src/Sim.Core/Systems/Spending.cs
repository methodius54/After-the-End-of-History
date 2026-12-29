using System;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core.Systems
{
    /// <summary>
    /// Pops' spending (plan step 3.3a, spec 7.2, 7.4 and 7.7), through the household purse
    /// (SPEC-032).
    /// <para>
    /// <b>Monthly, per state</b> (<see cref="MonthlyState"/>): first the purse's leftover from the
    /// month just ended (money its markets couldn't spend) goes back to the pops by what each
    /// put in. Then each pop budgets a month by <see cref="Households.Spend"/> on its income
    /// (<c>Pops.Income</c>, after income tax, which is withheld at source) at the prices its
    /// pops face today, with the wealth effect (3% of its deposits a year, spec 7.4) and the
    /// public share of services paid by the state (7.7). Saving is what stays in deposits. The
    /// month's spending moves from deposits into the purse (<c>States.HouseholdCash</c>; a pop
    /// short of deposits cuts its whole basket in proportion), and the state's money a day per
    /// product into <c>States.HouseholdDemand</c>.
    /// </para>
    /// <para>
    /// <b>Daily</b> (<see cref="Daily"/>, after Markets and Services): markets and services treat
    /// the purses' money as part of the stand-in buyer (it spends a fixed sum ÷ the price it
    /// faces, as households do), so households share its fill ratio, caps and pops subsidies.
    /// Services charge each purse its share directly; here, what households paid in each goods,
    /// housing and network market (<c>Scratch.HouseholdPaid</c>, per pair where the stand-in was
    /// split into slices) is shared out to the states' purses by the money each ordered,
    /// cumulatively, so the purses pay exactly what sellers received from households.
    /// </para>
    /// <para>
    /// <b>Durables</b> (spec 7.3, step 3.3b): cars, consumer electronics and household goods are
    /// stocks per pop (<c>Pops.DurableStocks</c>, in units). <see cref="Households.Spend"/> gives
    /// each item's budget (units a year); the target stock is that × the item's life, and the pop
    /// buys stock ÷ life + 20% of (target − stock) a year, never below 0, with the retail margin
    /// following. Buying above or below the budget comes out of or stays in deposits, so a pop
    /// below its target spends savings on durables and one above it saves. Each month the stock
    /// gains what was bought (after any cut for short deposits) and loses stock ÷ life ÷ 12.
    /// STOPGAP(SG-031): stocks gain what was ordered, even where a short market refunds part of
    /// the money; deferral (7.3's second rule) waits for SPEC-037.
    /// </para>
    /// <para>
    /// <b>Prices</b> (SPEC-035): budget shares above needs and the product splits inside each
    /// category bend with the state's prices against reference (<see cref="Households.PriceFactors"/>,
    /// once per state and month).
    /// </para>
    /// <para>
    /// <b>Mixed provision</b> (SPEC-039): where a service's public part is waiting, a pop buys
    /// the waiting part of its public use privately if it can afford it (<see cref="GoPrivate"/>),
    /// paid out of its spending above needs; the state's share bought so is
    /// <c>States.HouseholdPrivateShare</c>, which <c>Services</c> serves with the paying buyers.
    /// </para>
    /// <para>
    /// Not yet: substitution (3.3c, SPEC-038), consumer credit and housing ownership (M4–M5).
    /// </para>
    /// <para>No allocation: per-state work space on the stack.</para>
    /// </summary>
    public static class Spending
    {
        /// <summary>Spec 7.4: spending above needs rises by this share of financial wealth a year.</summary>
        public static readonly Fixed WealthEffect = Fixed.FromRatio(3, 100);

        /// <summary>Spec 7.3: purchases a year close this share of the gap between target and stock.</summary>
        public static readonly Fixed DurablesAdjustment = Fixed.FromRatio(20, 100);

        /// <summary>
        /// SPEC-039 (*estimates*): a pop buys all of its waiting public use of a service privately
        /// if that costs at most this share of its spending above needs...
        /// </summary>
        public static readonly Fixed GoPrivateFully = Fixed.FromRatio(10, 100);
        /// <summary>...falling linearly to none at this share.</summary>
        public static readonly Fixed GoPrivateNone = Fixed.FromRatio(20, 100);

        /// <summary>Shares out what households paid in goods, housing and network markets today to the states' purses.</summary>
        public static void Daily(SimState state)
        {
            var scratch = state.Scratch;
            var demand = state.States.HouseholdDemand;
            int products = state.Data.Products.Count, nations = state.NationCount;
            int regional = state.Markets.RegionalCount;
            Array.Clear(scratch.HouseholdMoneySoFar, 0, scratch.HouseholdMoneySoFar.Length);
            Array.Clear(scratch.HouseholdPaidSoFar, 0, scratch.HouseholdPaidSoFar.Length);
            if (scratch.SlicesActive != 0)
            {
                int last = state.Regions.Count - 1;
                int used = (scratch.RegionPairStart[last] + scratch.RegionPairCount[last]) * products;
                Array.Clear(scratch.HouseholdPairMoneySoFar, 0, used);
                Array.Clear(scratch.HouseholdPairPaidSoFar, 0, used);
            }

            for (int s = 0; s < state.States.Count; s++)
            {
                int row = s * products;
                Fixed paidToday = Fixed.Zero;
                for (int p = 0; p < products; p++)
                {
                    Fixed money = demand[row + p];
                    if (money == Fixed.Zero)
                        continue;
                    int m = Markets.OutputMarket(state, s, p);
                    if (m < 0)
                        continue; // services: paid in Services
                    if (m < regional && scratch.HouseholdByPair[m] != 0)
                    {
                        int g = scratch.PairOf[state.States.Region[s] * nations + state.States.Owner[s]] * products + p;
                        scratch.HouseholdPairMoneySoFar[g] += money;
                        Fixed upTo = Fixed.MulDiv(scratch.HouseholdPairPaid[g], scratch.HouseholdPairMoneySoFar[g], scratch.HouseholdPairMoney[g]);
                        paidToday += upTo - scratch.HouseholdPairPaidSoFar[g];
                        scratch.HouseholdPairPaidSoFar[g] = upTo;
                    }
                    else
                    {
                        scratch.HouseholdMoneySoFar[m] += money;
                        Fixed upTo = Fixed.MulDiv(scratch.HouseholdPaid[m], scratch.HouseholdMoneySoFar[m], scratch.HouseholdMoney[m]);
                        paidToday += upTo - scratch.HouseholdPaidSoFar[m];
                        scratch.HouseholdPaidSoFar[m] = upTo;
                    }
                }
                state.States.HouseholdCash[s] -= paidToday;
            }
        }

        /// <summary>One state's monthly budget: refund the purse's leftover, then each pop budgets the month.</summary>
        public static void MonthlyState(SimState state, int s) => MonthlyState(state, s, false);

        /// <summary>
        /// As <see cref="MonthlyState(SimState, int)"/>; with <paramref name="durablesAtTarget"/>
        /// the pops' durable stocks are first set to their targets (for building the test world,
        /// so its first month buys exactly the durables budget).
        /// </summary>
        internal static void MonthlyState(SimState state, int s, bool durablesAtTarget)
        {
            var data = state.Data;
            var pops = state.Pops;
            int products = data.Products.Count;
            int start = state.States.PopStart[s], end = start + state.States.PopCount[s];
            RefundLeftover(state, s, start, end);

            Span<Fixed> unitPrice = stackalloc Fixed[products];
            Span<Fixed> payShare = stackalloc Fixed[products];
            Span<Fixed> quantity = stackalloc Fixed[products];
            Span<Fixed> daily = stackalloc Fixed[products];
            Span<Fixed> bought = stackalloc Fixed[DataCounts.Durables];
            Span<Fixed> categoryFactor = stackalloc Fixed[data.Budget.Count];
            Span<Fixed> split = stackalloc Fixed[data.Budget.Product.Length];
            Prices(state, s, unitPrice, payShare);
            Households.PriceFactors(data, unitPrice, categoryFactor, split);
            daily.Clear();

            // SPEC-039: per service category, the share of pops' use that is public and waiting
            // (public share × waiting share), for mixed provision only (0 < public share < 1).
            int categories = data.ServiceCount, firstService = data.FirstService;
            Span<Fixed> waited = stackalloc Fixed[categories];
            Span<Fixed> goPrivate = stackalloc Fixed[categories];
            Span<Fixed> publicValue = stackalloc Fixed[categories];
            Span<Fixed> privateValue = stackalloc Fixed[categories];
            Span<Fixed> popPay = stackalloc Fixed[products];
            publicValue.Clear();
            privateValue.Clear();
            bool anyWaiting = false;
            for (int c = 0; c < categories; c++)
            {
                int r = s * categories + c;
                Fixed publicShare = state.Services.ProvisionPublicShare[r], waiting = state.Services.WaitingShare[r];
                bool mixed = publicShare > Fixed.Zero && publicShare < Fixed.One && waiting > Fixed.Zero;
                waited[c] = mixed ? publicShare * waiting : Fixed.Zero;
                anyWaiting |= waited[c] != Fixed.Zero;
            }

            Fixed cash = Fixed.Zero;
            for (int i = start; i < end; i++)
            {
                pops.Contribution[i] = Fixed.Zero;
                int o = pops.Occupation[i];
                if (pops.Size[i] == 0)
                    continue;
                quantity.Clear();
                Fixed deposits = pops.Deposits[i];
                Fixed income = Fixed.Max(Fixed.Zero, pops.Income[i]);
                var budget = Households.Spend(data, pops.Size[i], income, Fixed.Zero,
                    data.Occupations.SavingRate[o], data.Occupations.NeedsMultiplier[o],
                    unitPrice, payShare, deposits * WealthEffect, categoryFactor, split, quantity);
                ReadOnlySpan<Fixed> pay = payShare;
                if (anyWaiting && GoPrivate(budget.AboveNeeds, quantity, unitPrice, waited, firstService, goPrivate))
                {
                    // Pay for the part bought privately out of spending above needs: budget again
                    // with the higher pay shares, which shrinks every category by its share.
                    payShare.CopyTo(popPay);
                    for (int c = 0; c < categories; c++)
                        popPay[firstService + c] += waited[c] * goPrivate[c];
                    quantity.Clear();
                    Households.Spend(data, pops.Size[i], income, Fixed.Zero,
                        data.Occupations.SavingRate[o], data.Occupations.NeedsMultiplier[o],
                        unitPrice, popPay, deposits * WealthEffect, categoryFactor, split, quantity);
                    pay = popPay;
                }
                else
                    goPrivate.Clear();
                PlanDurables(data, pops, i, unitPrice, quantity, durablesAtTarget, bought);

                // A year's cost to the pop, and what it can put in this month.
                Fixed year = Fixed.Zero;
                for (int p = 0; p < products; p++)
                    if (quantity[p] != Fixed.Zero)
                        year += quantity[p] * unitPrice[p] * pay[p];
                Fixed month = year * SimCalendar.TicksPerMonth / SimCalendar.TicksPerYear;
                Fixed scale = month <= Fixed.Zero || deposits <= Fixed.Zero ? Fixed.Zero
                    : month <= deposits ? Fixed.One : deposits / month;
                UpdateDurables(data, pops, i, bought, scale);
                if (scale == Fixed.Zero)
                    continue;
                Fixed paid = scale == Fixed.One ? month : month * scale;
                pops.Deposits[i] = deposits - paid;
                pops.Contribution[i] = paid;
                cash += paid;
                for (int p = 0; p < products; p++)
                    if (quantity[p] != Fixed.Zero)
                    {
                        // Goods, housing, networks: what the pop pays; services: the value of its use.
                        Fixed value = quantity[p] * unitPrice[p];
                        if (scale != Fixed.One)
                            value *= scale;
                        daily[p] += value / SimCalendar.TicksPerYear;
                        int c = p - firstService;
                        if (c >= 0 && waited[c] != Fixed.Zero)
                        {
                            publicValue[c] += value * state.Services.ProvisionPublicShare[s * categories + c];
                            if (goPrivate[c] != Fixed.Zero)
                                privateValue[c] += value * waited[c] * goPrivate[c];
                        }
                    }
            }
            state.States.HouseholdCash[s] += cash;
            var demand = state.States.HouseholdDemand;
            for (int p = 0; p < products; p++)
                demand[s * products + p] = daily[p];
            for (int c = 0; c < categories; c++)
                state.States.HouseholdPrivateShare[s * categories + c] = publicValue[c] == Fixed.Zero ? Fixed.Zero
                    : Fixed.Min(Fixed.One, privateValue[c] / publicValue[c]);
        }

        /// <summary>
        /// SPEC-039: per service category, the share <paramref name="goPrivate"/> of the pop's
        /// waiting public use it buys privately: all of it if the waiting part's cost (a year, at
        /// the full price) is at most <see cref="GoPrivateFully"/> of its spending above needs,
        /// falling linearly to none at <see cref="GoPrivateNone"/>. Returns whether any is bought.
        /// </summary>
        private static bool GoPrivate(Fixed aboveNeeds, ReadOnlySpan<Fixed> quantity, ReadOnlySpan<Fixed> unitPrice,
            ReadOnlySpan<Fixed> waited, int firstService, Span<Fixed> goPrivate)
        {
            bool any = false;
            Fixed full = aboveNeeds * GoPrivateFully, none = aboveNeeds * GoPrivateNone;
            for (int c = 0; c < waited.Length; c++)
            {
                goPrivate[c] = Fixed.Zero;
                int p = firstService + c;
                if (waited[c] == Fixed.Zero || quantity[p] == Fixed.Zero || aboveNeeds <= Fixed.Zero)
                    continue;
                Fixed cost = quantity[p] * unitPrice[p] * waited[c];
                goPrivate[c] = cost <= full ? Fixed.One : cost >= none ? Fixed.Zero : (none - cost) / (none - full);
                any |= goPrivate[c] != Fixed.Zero;
            }
            return any;
        }

        /// <summary>
        /// Replaces the durables budget in <paramref name="quantity"/> (units a year, from
        /// <see cref="Households.Spend"/>) with spec 7.3's purchases, moving the retail margin with
        /// it, and writes the purchases to <paramref name="bought"/>.
        /// </summary>
        private static void PlanDurables(StaticData data, PopStore pops, int i, Span<Fixed> unitPrice,
            Span<Fixed> quantity, bool atTarget, Span<Fixed> bought)
        {
            var budget = data.Budget;
            Fixed marginChange = Fixed.Zero;
            for (int d = 0; d < DataCounts.Durables; d++)
            {
                int p = budget.DurableProduct[d], k = i * DataCounts.Durables + d;
                Fixed life = budget.DurableLife[d];
                Fixed flow = quantity[p];
                Fixed target = flow * life;
                if (atTarget)
                    pops.DurableStocks[k] = target;
                Fixed stock = pops.DurableStocks[k];
                Fixed buy = Fixed.Max(Fixed.Zero, stock / life + (target - stock) * DurablesAdjustment);
                marginChange += (buy - flow) * unitPrice[p];
                quantity[p] = buy;
                bought[d] = buy;
            }
            if (marginChange != Fixed.Zero)
            {
                int retail = data.RetailProduct;
                quantity[retail] = Fixed.Max(Fixed.Zero, quantity[retail] + marginChange * Households.RetailMargin / unitPrice[retail]);
            }
        }

        /// <summary>A month of the pop's durables: what it bought (× <paramref name="scale"/>, for short deposits) in, wear out.</summary>
        private static void UpdateDurables(StaticData data, PopStore pops, int i, Span<Fixed> bought, Fixed scale)
        {
            var budget = data.Budget;
            for (int d = 0; d < DataCounts.Durables; d++)
            {
                int k = i * DataCounts.Durables + d;
                Fixed stock = pops.DurableStocks[k];
                Fixed got = scale == Fixed.One ? bought[d] : bought[d] * scale;
                Fixed change = (got - stock / budget.DurableLife[d]) * SimCalendar.TicksPerMonth / SimCalendar.TicksPerYear;
                pops.DurableStocks[k] = Fixed.Max(Fixed.Zero, stock + change);
            }
        }

        /// <summary>The purse's leftover back to the state's pops by their contributions, cumulatively.</summary>
        private static void RefundLeftover(SimState state, int s, int start, int end)
        {
            var pops = state.Pops;
            Fixed leftover = state.States.HouseholdCash[s];
            if (leftover <= Fixed.Zero)
                return;
            Fixed total = Fixed.Zero;
            for (int i = start; i < end; i++)
                total += pops.Contribution[i];
            if (total == Fixed.Zero)
                return;
            Fixed soFar = Fixed.Zero, givenSoFar = Fixed.Zero;
            for (int i = start; i < end; i++)
            {
                if (pops.Contribution[i] == Fixed.Zero)
                    continue;
                soFar += pops.Contribution[i];
                Fixed upTo = Fixed.MulDiv(leftover, soFar, total);
                pops.Deposits[i] += upTo - givenSoFar;
                givenSoFar = upTo;
            }
            state.States.HouseholdCash[s] = leftover - givenSoFar;
        }

        /// <summary>
        /// The price a unit the state's pops face for each product (goods and networks in the
        /// region's market, after the nation's cap and pops subsidy; housing in the state's
        /// market; services at the state's price), and the share of it they pay (below 1 for
        /// services under public provision). Products pops don't buy get the reference price.
        /// </summary>
        public static void Prices(SimState state, int s, Span<Fixed> unitPrice, Span<Fixed> payShare)
        {
            var data = state.Data;
            var products = data.Products;
            int nation = state.States.Owner[s];
            for (int p = 0; p < products.Count; p++)
            {
                payShare[p] = Fixed.One;
                Fixed batchPrice;
                if (products.Kind[p] == ProductKind.Service)
                {
                    int r = s * data.ServiceCount + p - data.FirstService;
                    batchPrice = state.Services.Price[r];
                    payShare[p] = Fixed.One - state.Services.ProvisionPublicShare[r];
                }
                else
                {
                    int m = Markets.OutputMarket(state, s, p);
                    batchPrice = m < 0 ? products.ReferencePrice[p] * products.Batch[p] : Markets.PopsPrice(state, nation, m, out _);
                }
                unitPrice[p] = batchPrice / products.Batch[p];
            }
        }
    }
}
