using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core
{
    /// <summary>
    /// Checks the structural invariants every system relies on: states, provinces and pops are
    /// laid out in contiguous ranges that cover everything, every back-reference agrees with the
    /// ranges, every owner and region index is valid, each province's pops come in whole
    /// identity groups of one pop per occupation in <see cref="Occupation"/> order, and every
    /// slot controls a real nation. Run on loaded saves, so a corrupt or tampered file
    /// fails with a message instead of crashing a system later.
    /// </summary>
    public static class SimStateLayout
    {
        /// <summary>A description of the first problem found, or null if the layout is consistent.</summary>
        public static string? FindProblem(SimState state)
        {
            int nextProvince = 0;
            int nextPop = 0;
            for (int s = 0; s < state.States.Count; s++)
            {
                if ((uint)state.States.Owner[s] >= (uint)state.NationCount)
                    return $"state {s} has owner {state.States.Owner[s]}, but there are {state.NationCount} nations.";
                if ((uint)state.States.Region[s] >= (uint)state.Regions.Count)
                    return $"state {s} is in region {state.States.Region[s]}, but there are {state.Regions.Count} regions.";
                if (state.States.ProvinceStart[s] != nextProvince || state.States.ProvinceCount[s] <= 0)
                    return $"state {s}'s provinces don't start right after the previous state's, or it has none.";
                if (state.States.PopStart[s] != nextPop)
                    return $"state {s}'s pops don't start right after the previous state's.";

                // Compare against the space left rather than adding first: a crafted count near
                // int.MaxValue would overflow the addition.
                if (state.States.ProvinceCount[s] > state.Provinces.Count - nextProvince)
                    return $"state {s}'s provinces run past the last province.";
                int provinceEnd = nextProvince + state.States.ProvinceCount[s];

                for (int p = nextProvince; p < provinceEnd; p++)
                {
                    if (state.Provinces.State[p] != s)
                        return $"province {p} says it is in state {state.Provinces.State[p]}, but state {s}'s range holds it.";
                    if (state.Provinces.PopStart[p] != nextPop || state.Provinces.PopCount[p] <= 0)
                        return $"province {p}'s pops don't start right after the previous province's, or it has none.";
                    if (state.Provinces.PopCount[p] % DataCounts.Occupations != 0)
                        return $"province {p} has {state.Provinces.PopCount[p]} pops, not whole identity groups of {DataCounts.Occupations}.";

                    if (state.Provinces.PopCount[p] > state.Pops.Count - nextPop)
                        return $"province {p}'s pops run past the last pop.";
                    int popEnd = nextPop + state.Provinces.PopCount[p];
                    for (int i = nextPop; i < popEnd; i++)
                    {
                        if (state.Pops.Province[i] != p)
                            return $"pop {i} says it is in province {state.Pops.Province[i]}, but province {p}'s range holds it.";
                        if (state.Pops.Occupation[i] != (i - nextPop) % DataCounts.Occupations)
                            return $"pop {i} has occupation {state.Pops.Occupation[i]}, out of order in its identity group.";
                        if (state.Pops.Size[i] < 0)
                            return $"pop {i} has a negative size.";
                    }
                    nextPop = popEnd;
                }

                if (state.States.PopCount[s] != nextPop - state.States.PopStart[s])
                    return $"state {s}'s pop count disagrees with its provinces' pops.";
                nextProvince = provinceEnd;
            }

            if (nextProvince != state.Provinces.Count)
                return $"states cover {nextProvince} provinces, but there are {state.Provinces.Count}.";
            if (nextPop != state.Pops.Count)
                return $"provinces cover {nextPop} pops, but there are {state.Pops.Count}.";

            for (int slot = 0; slot < state.Slots.Count; slot++)
            {
                if ((uint)state.Slots.Nation[slot] >= (uint)state.NationCount)
                    return $"slot {slot} controls nation {state.Slots.Nation[slot]}, but there are {state.NationCount} nations.";
                if (state.Slots.Corporation[slot] != -1)
                    return $"slot {slot} controls corporation {state.Slots.Corporation[slot]}, but corporations can't be slots yet.";
                if (state.Slots.IsHuman[slot] > 1)
                    return $"slot {slot} has IsHuman {state.Slots.IsHuman[slot]}, not 0 or 1.";
            }

            for (int r = 0; r < state.Regions.Count; r++)
            {
                if (state.Regions.Kind[r] != Stores.RegionKind.Earth)
                    return $"region {r} has kind {(int)state.Regions.Kind[r]}, but only Earth regions exist in Phase 1.";
            }

            for (int i = 0; i < state.Pops.Count; i++)
            {
                int first = i - state.Pops.Occupation[i]; // the group's first pop (occupation order is checked above)
                if (state.Pops.Culture[i] != state.Pops.Culture[first] || state.Pops.Language[i] != state.Pops.Language[first]
                    || state.Pops.Religion[i] != state.Pops.Religion[first])
                    return $"pop {i} has a different identity from the rest of its group.";
                Fixed education = Fixed.Zero;
                for (int level = 0; level < DataCounts.EducationLevels; level++)
                {
                    Fixed share = state.Pops.EducationShare[i * DataCounts.EducationLevels + level];
                    if (share < Fixed.Zero || share > Fixed.One)
                        return $"pop {i} has an education share outside 0 to 1.";
                    education += share;
                }
                if (education != Fixed.One)
                    return $"pop {i}'s education shares add up to {education}, not 1.";
            }
            return FindEconomyProblem(state);
        }

        /// <summary>Corporations and establishments (Phase 1).</summary>
        private static string? FindEconomyProblem(SimState state)
        {
            for (int k = 0; k < state.States.Wage.Length; k++)
            {
                if (state.States.Wage[k] < Fixed.Zero)
                    return $"state {k / DataCounts.Occupations} has a negative wage.";
            }

            // Pops' labour counts are in range.
            var pops = state.Pops;
            for (int i = 0; i < pops.Count; i++)
            {
                if (pops.Employed[i] < 0 || pops.Unemployed[i] < 0 || (long)pops.Employed[i] + pops.Unemployed[i] > pops.Size[i])
                    return $"pop {i} has {pops.Employed[i]} employed and {pops.Unemployed[i]} unemployed, outside 0 to its size {pops.Size[i]}.";
                if (pops.Underemployed[i] < 0 || pops.Underemployed[i] > pops.Employed[i]
                    || (pops.Underemployed[i] > 0 && state.Data.Occupations.Fallback[pops.Occupation[i]] < 0))
                    return $"pop {i} has {pops.Underemployed[i]} underemployed of {pops.Employed[i]} employed.";
                Fixed statuses = Fixed.Zero;
                for (int k = 0; k < DataCounts.EmploymentStatuses; k++)
                {
                    Fixed share = pops.EmploymentStatusShare[i * DataCounts.EmploymentStatuses + k];
                    if (share < Fixed.Zero)
                        return $"pop {i} has a negative employment status share.";
                    statuses += share;
                }
                if (statuses != Fixed.One)
                    return $"pop {i}'s employment status shares add up to {statuses}, not 1.";
                for (int d = 0; d < DataCounts.Durables; d++)
                    if (pops.DurableStocks[i * DataCounts.Durables + d] < Fixed.Zero)
                        return $"pop {i} has a negative durable stock.";
            }

            // Pops' job holders match establishments' staff, state by state and job occupation by
            // job occupation (underemployed people hold their occupation's fallback jobs).
            int buildings = state.Data.Buildings.Count;
            for (int s = 0; s < state.States.Count; s++)
            {
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    long staff = 0, employed = 0;
                    for (int b = 0; b < buildings; b++)
                        staff += state.Establishments.Staff[(s * buildings + b) * DataCounts.Occupations + o];
                    for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                        employed += Systems.Labour.JobHolders(state.Data, pops, i, o);
                    if (staff != employed)
                        return $"state {s}: establishments employ {staff} {(Occupation)o}, but its pops say {employed}.";
                }
            }

            var corporations = state.Corporations;
            for (int c = 0; c < corporations.Count; c++)
            {
                if ((uint)corporations.HomeNation[c] >= (uint)state.NationCount)
                    return $"corporation {c} has home nation {corporations.HomeNation[c]}, but there are {state.NationCount} nations.";
            }

            var est = state.Establishments;
            var data = state.Data;
            for (int e = 0; e < est.Count; e++)
            {
                Fixed shares = Fixed.Zero;
                for (int k = 0; k < Stores.EstablishmentStore.MaxOwners; k++)
                {
                    int owner = est.Owner[e * Stores.EstablishmentStore.MaxOwners + k];
                    Fixed share = est.OwnerShare[e * Stores.EstablishmentStore.MaxOwners + k];
                    if (owner == -1 ? share != Fixed.Zero : (uint)owner >= (uint)corporations.Count || share <= Fixed.Zero)
                        return $"establishment {e} has owner {owner} with share {share}.";
                    shares += share;
                }
                if (shares != Fixed.One)
                    return $"establishment {e}'s owner shares add up to {shares}, not 1.";

                for (int k = e * DataCounts.Occupations; k < (e + 1) * DataCounts.Occupations; k++)
                {
                    if (est.StaffTarget[k] < 0 || est.Staff[k] < 0 || est.Staff[k] > est.StaffTarget[k])
                        return $"establishment {e} has staff {est.Staff[k]} against a target of {est.StaffTarget[k]}; staff must be 0 to the target.";
                }

                Fixed ad = est.AutomationDisplacement[e], ag = est.AutomationAugmentation[e];
                if (ad < Fixed.Zero || ag < Fixed.Zero || ad + ag > Fixed.One)
                    return $"establishment {e} has automation a_d {ad} and a_g {ag}; each must be at least 0 and their sum at most 1.";
            }

            for (int row = 0; row < est.LineRowCount; row++)
            {
                int line = row % data.Lines.Count;
                for (int g = 0; g < DataCounts.GenerationsPerLine; g++)
                {
                    Fixed capital = est.Capital[row * DataCounts.GenerationsPerLine + g];
                    if (capital < Fixed.Zero)
                        return $"line row {row} has negative capital.";
                    if (capital != Fixed.Zero && g >= data.Lines.GenerationCount[line])
                        return $"line row {row} has capital in generation slot {g}, but line {data.Lines.Id[line]} has {data.Lines.GenerationCount[line]} generations.";
                }
                if (est.OutputStock[row] < Fixed.Zero)
                    return $"line row {row} has negative output stock.";
            }
            for (int row = 0; row < est.StockRowCount; row++)
                if (est.InputStock[row] < Fixed.Zero)
                    return $"input stock row {row} is negative.";

            var markets = state.Markets;
            for (int m = 0; m < markets.Count; m++)
            {
                Fixed reference = Systems.Markets.ReferenceBatchPrice(state, m);
                if (markets.Price[m] < reference / 5 || markets.Price[m] > reference * 5)
                    return $"market {m}'s price {markets.Price[m]} is outside 0.2–5× its reference {reference}.";
                if (markets.StandInBase[m] < Fixed.Zero || markets.Supply[m] < Fixed.Zero || markets.Demand[m] < Fixed.Zero)
                    return $"market {m} has negative supply, demand or stand-in demand.";
                if (markets.FillRatio[m] < Fixed.Zero || markets.FillRatio[m] > Fixed.One)
                    return $"market {m}'s fill ratio {markets.FillRatio[m]} is outside 0 to 1.";
                int product = Systems.Markets.MarketProduct(state, m);
                if (state.Data.Products.Pricing[product] == PricingRegime.Benchmark && m < markets.RegionalCount)
                {
                    if (Fixed.Abs(markets.Basis[m]) > markets.WorldPrice[product] / 2)
                        return $"market {m}'s basis {markets.Basis[m]} is beyond ±50% of the world price {markets.WorldPrice[product]}.";
                }
                else if (markets.Basis[m] != Fixed.Zero)
                    return $"market {m} has a basis but its good isn't priced by benchmark.";
            }
            for (int m = 0; m < markets.Count; m++)
            {
                Fixed sum = Fixed.Zero;
                for (int c = 0; c < MarketStore.BuyerClasses; c++)
                {
                    Fixed d = markets.DemandByClass[m * MarketStore.BuyerClasses + c];
                    if (d < Fixed.Zero)
                        return $"market {m} has negative demand in buyer class {c}.";
                    sum += d;
                }
                if (sum != markets.Demand[m])
                    return $"market {m}'s demand by class sums to {sum}, not its demand {markets.Demand[m]}.";
            }
            var stockSlots = state.Data.StockSlots;
            for (int row = 0; row < est.StockRowCount; row++)
            {
                int product = stockSlots.SlotProduct[row % stockSlots.TotalSlots];
                Fixed reference = state.Data.Products.ReferencePrice[product] * state.Data.Products.Batch[product];
                if (est.ContractPrice[row] < reference / 5 || est.ContractPrice[row] > reference * 5)
                    return $"input stock row {row}'s contract price {est.ContractPrice[row]} is outside 0.2–5× reference.";
            }
            for (int n = 0; n < state.NationCount; n++)
                if (state.Nations.Regime[n] > AllocationRegime.Planned)
                    return $"nation {n} has an unknown allocation regime {state.Nations.Regime[n]}.";
            foreach (byte flag in state.Nations.Priority)
                if (flag > 1)
                    return "a nation's priority list holds a value other than 0 or 1.";
            var goods = state.Data.Products;
            for (int i = 0; i < state.Nations.SubsidyRate.Length; i++)
            {
                Fixed rate = state.Nations.SubsidyRate[i];
                int product = i / Stores.NationStore.SubsidyKinds % goods.Count;
                if (rate < Fixed.Zero || rate > Fixed.One || (rate != Fixed.Zero && !Systems.Markets.IsRegionalProduct(goods, product)))
                    return $"subsidy entry {i}'s rate {rate} is outside 0 to 1, or set on a product that can't be subsidised.";
            }
            for (int i = 0; i < state.Nations.PriceCap.Length; i++)
            {
                Fixed cap = state.Nations.PriceCap[i];
                int product = i % goods.Count;
                Fixed reference = goods.ReferencePrice[product] * goods.Batch[product];
                if (cap != Fixed.Zero && (!Systems.Markets.CanCap(state.Data, product) || cap < reference / 5 || cap > reference * 5))
                    return $"price cap entry {i} ({cap}) is outside 0.2–5× reference, or set on a product that can't be capped.";
            }
            for (int i = 0; i < state.Nations.PriceFloor.Length; i++)
            {
                Fixed floor = state.Nations.PriceFloor[i], cap = state.Nations.PriceCap[i];
                int product = i % goods.Count;
                Fixed reference = goods.ReferencePrice[product] * goods.Batch[product];
                if (floor != Fixed.Zero && (!Systems.Markets.CanFloor(goods, product) || floor < reference / 5 || floor > reference * 5
                                            || (cap != Fixed.Zero && floor >= cap)))
                    return $"price floor entry {i} ({floor}) is outside 0.2–5× reference, not below the cap, or set on a product that can't have one.";
                if (state.Nations.Stockpile[i] < Fixed.Zero)
                    return $"stockpile entry {i} is negative.";
                var mode = state.Nations.FloorMode[i];
                if (mode != Stores.FloorMode.Deficiency && (mode != Stores.FloorMode.Intervention || floor == Fixed.Zero
                                                            || !Systems.Markets.CanIntervene(goods, product)))
                    return $"floor mode entry {i} ({mode}) is unknown or set without a floor.";
            }
            int lineCount = state.Data.Lines.Count;
            for (int row = 0; row < est.LineRowCount; row++)
            {
                int product = state.Data.Lines.Output[row % lineCount];
                Fixed reference = goods.ReferencePrice[product] * goods.Batch[product];
                if (goods.Pricing[product] == PricingRegime.Markup
                        ? est.Price[row] < reference / 5 || est.Price[row] > reference * 5
                        : est.Price[row] != Fixed.Zero)
                    return $"line row {row}'s asking price {est.Price[row]} is outside 0.2–5× reference, or set for a good not priced by markup.";
            }
            for (int p = 0; p < goods.Count; p++)
            {
                Fixed reference = goods.ReferencePrice[p] * goods.Batch[p];
                if (goods.Pricing[p] == PricingRegime.Benchmark
                        ? markets.WorldPrice[p] < reference / 5 || markets.WorldPrice[p] > reference * 5
                        : markets.WorldPrice[p] != Fixed.Zero)
                    return $"product {p}'s world price {markets.WorldPrice[p]} is outside 0.2–5× reference, or set for a good not priced by benchmark.";
            }
            var services = state.Services;
            int categories = state.Data.ServiceCount;
            int administration = Systems.Services.AdministrationCategory(state.Data);
            for (int r = 0; r < services.Count; r++)
            {
                Fixed reference = Systems.Services.ReferenceBatchPrice(state.Data, r % categories);
                if (services.Price[r] < reference / 5 || services.Price[r] > reference * 5)
                    return $"service row {r}'s price {services.Price[r]} is outside 0.2–5× reference.";
                if (services.ProvisionPublicShare[r] < Fixed.Zero || services.ProvisionPublicShare[r] > Fixed.One
                        || (r % categories == administration && services.ProvisionPublicShare[r] != Fixed.One))
                    return $"service row {r}'s public share {services.ProvisionPublicShare[r]} is outside 0 to 1, or administration isn't fully public.";
                if (services.WaitingShare[r] < Fixed.Zero || services.WaitingShare[r] > Fixed.One)
                    return $"service row {r}'s waiting share {services.WaitingShare[r]} is outside 0 to 1.";
                Fixed privateShare = state.States.HouseholdPrivateShare[r];
                if (privateShare < Fixed.Zero || privateShare > Fixed.One)
                    return $"service row {r}'s household private share {privateShare} is outside 0 to 1.";
                if (services.Quality[r] < Fixed.Zero || services.Quality[r] > Fixed.FromRatio(3, 2))
                    return $"service row {r}'s quality {services.Quality[r]} is outside 0 to 1.5.";
                if (services.Capacity[r] < Fixed.Zero || services.StandInBase[r] < Fixed.Zero)
                    return $"service row {r} has negative capacity or stand-in demand.";
                for (int b = 0; b < Stores.ServiceStore.Buyers; b++)
                    if (services.Demand[r * Stores.ServiceStore.Buyers + b] < Fixed.Zero)
                        return $"service row {r} has negative demand.";
            }
            return null;
        }
    }
}
