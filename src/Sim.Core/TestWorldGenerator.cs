using System.Collections.Generic;
using Sim.Core.Data;
using Sim.Core.Stores;

namespace Sim.Core
{
    /// <summary>Size and shape of a generated test world. Defaults give about 3,000 provinces and 81,000 pops.</summary>
    public sealed class TestWorldConfig
    {
        public int ProvinceCount = 3_000;
        /// <summary>At least 4: nations 0 to 3 are the four majors, in <see cref="Major"/> order.</summary>
        public int NationCount = 50;
        public int MinProvincesPerState = 3;
        public int MaxProvincesPerState = 9;
        /// <summary>Identity groups (culture, language, religion) per province; each has 9 occupation pops.</summary>
        public int MinIdentityGroups = 2;
        public int MaxIdentityGroups = 4;
        /// <summary>People per minority identity group. About 3 million people per province, 9 billion in all.</summary>
        public int MinGroupSize = 50_000;
        public int MaxGroupSize = 700_000;
        /// <summary>How many times larger the native group (the owner's culture) is than a minority group: about 75% native.</summary>
        public int NativeGroupMultiplier = 6;
        /// <summary>How much likelier a major is to own a given state than another nation.</summary>
        public int MajorStateWeight = 8;
        public int CultureCount = 120;
        public int LanguageCount = 100;
        public int ReligionCount = 12;
        /// <summary>
        /// Levels of capacity per million people for each line a state has, before a 50–150%
        /// random factor: about 300,000 levels ($300tn of output a year) on 9 billion people.
        /// </summary>
        public Fixed LevelsPerMillionPeople = Fixed.FromRatio(1, 2);
    }

    /// <summary>
    /// Builds a random but fully deterministic world for tests and benchmarks: the same seed
    /// and config always give the same state. All randomness comes from the sim's own
    /// <see cref="SimRandom"/>, drawn in a fixed order, and the sim continues from that RNG.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Not a real scenario (SPEC-016): plausible sizes, no geography or history. Nations 0 to 3
    /// are the four majors (United States, Europe, China, Russia), more likely to own states,
    /// each in its own market regions from SPEC-009's table; every other nation has one home
    /// region among the rest. There are 4 player slots, one per major; slot 0 is human.
    /// </para>
    /// <para>
    /// Pops follow D1 in docs/phase1-plan.md: each province has 2 to 4 identity groups, and
    /// each group has one pop per occupation, in occupation order. The first group in a
    /// province is the owning nation's culture and language, and several times larger.
    /// </para>
    /// <para>
    /// Establishments: every state has a line row for every line, and a line is present with
    /// a probability by building category (services, housing and government everywhere,
    /// extraction in a third of states). A present line gets capital in its base generation for
    /// a size proportional to the state's population. Each establishment belongs entirely to
    /// its nation's domestic sector corporation for its building type. Automation is the
    /// 2037 base automation from the data, all as displacement (spec 5.3), averaged over the
    /// building's lines; nations other than the majors copy China's or Russia's figures
    /// (STOPGAP(SG-009)).
    /// </para>
    /// <para>Generation runs once, outside the tick, so it may allocate.</para>
    /// </remarks>
    public static partial class TestWorldGenerator
    {
        public const int RegionCount = 26;
        public const int SlotCount = DataCounts.Majors;

        // Region ids from SPEC-009 section 1 (docs/spec-009-trade.md).
        private static readonly int[] UnitedStatesRegions = { 0, 1, 2 };
        private static readonly int[] EuropeRegions = { 7, 8, 9, 10 };
        private static readonly int[] ChinaRegions = { 21, 22 };
        private static readonly int[] RussiaRegions = { 12, 13 };
        private static readonly int[] OtherRegions = { 3, 4, 5, 6, 11, 14, 15, 16, 17, 18, 19, 20, 23, 24, 25 };

        /// <summary>Typical occupation weights (percent), each scaled by 50–150% per identity group.</summary>
        private static readonly int[] OccupationWeights = { 10, 20, 30, 15, 1, 3, 12, 6, 3 };

        /// <summary>
        /// Education shares (percent: basic, secondary, tertiary, advanced) by occupation, chosen to
        /// respect each occupation's minimum education (Phase 1 spec 8.1). Test values, not data.
        /// </summary>
        private static readonly int[,] EducationByOccupation =
        {
            { 60, 35, 5, 0 },  // farmers
            { 40, 55, 5, 0 },  // labourers
            { 25, 60, 15, 0 }, // service workers
            { 0, 80, 20, 0 },  // skilled workers
            { 0, 80, 18, 2 },  // military
            { 0, 40, 55, 5 },  // officials
            { 0, 0, 80, 20 },  // professionals
            { 0, 0, 65, 35 },  // technologists
            { 10, 40, 40, 10 }, // capitalists
        };

        public static SimState Generate(StaticData data, ulong seed) => Generate(data, seed, new TestWorldConfig());

        public static SimState Generate(StaticData data, ulong seed, TestWorldConfig config)
        {
            Validate(config);
            var random = SimRandom.FromSeed(seed);

            // Pass 1: structure. Group provinces into states; give each state an owner and a region.
            // List<T> is like Java's ArrayList; fine here, since this isn't tick code.
            var provincesPerState = new List<int>();
            var stateOwners = new List<int>();
            var stateRegions = new List<int>();
            int assigned = 0;
            while (assigned < config.ProvinceCount)
            {
                int size = RandomBetween(random, config.MinProvincesPerState, config.MaxProvincesPerState);
                if (size > config.ProvinceCount - assigned)
                    size = config.ProvinceCount - assigned; // last state takes the remainder
                provincesPerState.Add(size);
                int owner = PickOwner(random, config);
                stateOwners.Add(owner);
                stateRegions.Add(PickRegion(random, owner));
                assigned += size;
            }

            var groupsPerProvince = new int[config.ProvinceCount];
            int popCount = 0;
            for (int p = 0; p < config.ProvinceCount; p++)
            {
                groupsPerProvince[p] = RandomBetween(random, config.MinIdentityGroups, config.MaxIdentityGroups);
                popCount += groupsPerProvince[p] * DataCounts.Occupations;
            }

            var counts = new SimStateCounts(config.NationCount, RegionCount, provincesPerState.Count,
                config.ProvinceCount, popCount, SlotCount, config.NationCount * data.Buildings.Count);
            var state = new SimState(data, counts, random);

            for (int r = 0; r < RegionCount; r++)
                state.Regions.Kind[r] = RegionKind.Earth;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                state.Slots.Nation[slot] = slot; // slot i plays major i
                state.Slots.Corporation[slot] = -1;
                state.Slots.IsHuman[slot] = (byte)(slot == 0 ? 1 : 0);
            }

            // Pass 2: fill ranges. Provinces and pops are laid out contiguously in state order,
            // each identity group's pops in occupation order.
            int province = 0;
            int pop = 0;
            for (int s = 0; s < state.States.Count; s++)
            {
                state.States.Owner[s] = stateOwners[s];
                state.States.Region[s] = stateRegions[s];
                state.States.ProvinceStart[s] = province;
                state.States.ProvinceCount[s] = provincesPerState[s];
                state.States.PopStart[s] = pop;

                for (int i = 0; i < provincesPerState[s]; i++, province++)
                {
                    state.Provinces.State[province] = s;
                    state.Provinces.PopStart[province] = pop;
                    state.Provinces.PopCount[province] = groupsPerProvince[province] * DataCounts.Occupations;

                    for (int j = 0; j < state.Provinces.PopCount[province]; j++, pop++)
                    {
                        state.Pops.Province[pop] = province;
                        state.Pops.Occupation[pop] = (byte)(j % DataCounts.Occupations);
                    }
                }

                state.States.PopCount[s] = pop - state.States.PopStart[s];
            }

            // Pass 3: identity groups and pop attributes, in pop order.
            var weights = new long[DataCounts.Occupations];
            for (int first = 0; first < popCount; first += DataCounts.Occupations)
            {
                int p = state.Pops.Province[first];
                int nation = state.States.Owner[state.Provinces.State[p]];
                bool native = first == state.Provinces.PopStart[p];

                short culture = (short)(native ? nation % config.CultureCount : random.NextInt(config.CultureCount));
                short language = (short)(native ? nation % config.LanguageCount : random.NextInt(config.LanguageCount));
                byte religion = (byte)random.NextInt(config.ReligionCount);
                long groupSize = RandomBetween(random, config.MinGroupSize, config.MaxGroupSize) * (native ? config.NativeGroupMultiplier : 1L);
                var working = Fixed.FromRaw(RandomBetween(random, 5_800, 6_800)); // working age; about a quarter of it not seeking work (spec 8.2)
                var retired = Fixed.FromRaw(RandomBetween(random, 1_000, 2_500));

                long totalWeight = 0;
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    weights[o] = OccupationWeights[o] * (long)RandomBetween(random, 50, 150);
                    totalWeight += weights[o];
                }

                long placed = 0;
                for (int o = 0; o < DataCounts.Occupations; o++)
                {
                    int i = first + o;
                    long size = groupSize * weights[o] / totalWeight;
                    placed += size;
                    state.Pops.Size[i] = (int)size;
                    state.Pops.Culture[i] = culture;
                    state.Pops.Language[i] = language;
                    state.Pops.Religion[i] = religion;
                    state.Pops.WorkingShare[i] = working;
                    state.Pops.RetiredShare[i] = retired;
                    for (int level = 0; level < DataCounts.EducationLevels; level++)
                        state.Pops.EducationShare[i * DataCounts.EducationLevels + level] =
                            Fixed.FromRatio(EducationByOccupation[o, level], 100);
                    state.Pops.Wealth[i] = RandomScale(random);
                    state.Pops.Militancy[i] = RandomScale(random);
                    state.Pops.Consciousness[i] = RandomScale(random);
                }
                // Truncation leftovers go to service workers, the largest group.
                state.Pops.Size[first + (int)Occupation.ServiceWorkers] += (int)(groupSize - placed);
            }

            GenerateWages(state, random);
            GenerateEmploymentStatus(state);
            GenerateEstablishments(state, random, config);
            return state;
        }

        /// <summary>
        /// Starting employment status shares (formal, self-employed, gig, informal, not seeking)
        /// for each major, percent (spec 8.2). STOPGAP(SG-028): no gig work until platform
        /// corporations (M4), so the gig share is counted as formal.
        /// </summary>
        private static readonly int[,] MajorStatusShares =
        {
            { 67, 5, 0, 3, 25 },  // US 62/5/5/3/25
            { 61, 8, 0, 5, 26 },  // Europe 58/8/3/5/26
            { 45, 10, 0, 25, 20 }, // China 35/10/10/25/20
            { 58, 5, 0, 12, 25 }, // Russia 55/5/3/12/25
        };

        /// <summary>
        /// Every pop's employment status shares from its nation (spec 8.2; SPEC-031: other nations
        /// copy China's or Russia's alternately by nation id, STOPGAP(SG-009)). No random draws.
        /// </summary>
        private static void GenerateEmploymentStatus(SimState state)
        {
            const int S = DataCounts.EmploymentStatuses;
            for (int s = 0; s < state.States.Count; s++)
            {
                int nation = state.States.Owner[s];
                int major = nation < DataCounts.Majors ? nation : (int)Major.China + nation % 2;
                for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                    for (int k = 0; k < S; k++)
                        state.Pops.EmploymentStatusShare[i * S + k] = Fixed.FromRatio(MajorStatusShares[major, k], 100);
            }
        }

        /// <summary>
        /// Relative wages by occupation, skilled workers = 100 (spec 8.4). Capitalists own rather
        /// than work, so they have no wage.
        /// </summary>
        private static readonly int[] WageRelativity = { 60, 75, 65, 100, 100, 120, 160, 200, 0 };

        /// <summary>A skilled worker's 2037 yearly wage in money units ($1,000) for each major: test values.</summary>
        private static readonly int[] MajorSkilledWage = { 85, 60, 28, 20 };

        /// <summary>
        /// Yearly wages: a skilled wage per nation (the majors' from <see cref="MajorSkilledWage"/>,
        /// others 4–40), ±10% per state, times the occupation relativities.
        /// </summary>
        private static void GenerateWages(SimState state, SimRandom random)
        {
            var skilled = new int[state.NationCount];
            for (int n = 0; n < state.NationCount; n++)
                skilled[n] = n < DataCounts.Majors ? MajorSkilledWage[n] : RandomBetween(random, 4, 40);

            for (int s = 0; s < state.States.Count; s++)
            {
                Fixed stateWage = Fixed.FromInt(skilled[state.States.Owner[s]]) * Fixed.FromRatio(RandomBetween(random, 90, 110), 100);
                for (int o = 0; o < DataCounts.Occupations; o++)
                    state.States.Wage[s * DataCounts.Occupations + o] = stateWage * Fixed.FromRatio(WageRelativity[o], 100);
            }
        }

        /// <summary>Chance (percent) that a state has a given line, by building category.</summary>
        private static int PresencePercent(string category, string building)
        {
            switch (building)
            {
                case "residential_housing": case "government_office": case "retail_hub":
                case "school": case "hospital": case "construction_company":
                    return 100;
            }
            switch (category)
            {
                case "extraction": return 35;
                case "services": return 80;
                case "energy": return 50;
                default: return 40;
            }
        }

        private static void GenerateEstablishments(SimState state, SimRandom random, TestWorldConfig config)
        {
            var data = state.Data;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;
            var est = state.Establishments;
            var corporations = state.Corporations;

            for (int c = 0; c < corporations.Count; c++)
                corporations.HomeNation[c] = c / buildings;

            for (int s = 0; s < state.States.Count; s++)
            {
                int nation = state.States.Owner[s];
                // STOPGAP(SG-009): other nations copy China's or Russia's figures, the less automated majors.
                int major = nation < DataCounts.Majors ? nation : (int)Major.China + nation % 2;
                long people = 0;
                for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                    people += state.Pops.Size[i];
                Fixed millions = Fixed.FromRatio(people, 1_000_000);

                for (int b = 0; b < buildings; b++)
                {
                    int e = s * buildings + b;
                    int corporation = nation * buildings + b;
                    est.Owner[e * EstablishmentStore.MaxOwners] = corporation;
                    est.OwnerShare[e * EstablishmentStore.MaxOwners] = Fixed.One;
                    for (int k = 1; k < EstablishmentStore.MaxOwners; k++)
                        est.Owner[e * EstablishmentStore.MaxOwners + k] = -1;

                    int lineStart = data.Buildings.LineStart[b];
                    int lineCount = data.Buildings.LineCount[b];
                    Fixed automation = Fixed.Zero;
                    for (int l = lineStart; l < lineStart + lineCount; l++)
                    {
                        automation += data.Lines.BaseAutomation2037[l * DataCounts.Majors + major];
                        if (random.NextInt(100) >= PresencePercent(data.Buildings.Category[b], data.Buildings.Id[b]))
                            continue;
                        Fixed levels = millions * config.LevelsPerMillionPeople * Fixed.FromRatio(RandomBetween(random, 50, 150), 100);
                        Fixed capital = levels * data.CapitalClasses.Kappa[data.Lines.CapitalClass[l]]
                            * Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);
                        int slot = BaseGenerationSlot(data, l);
                        est.Capital[(s * lines + l) * DataCounts.GenerationsPerLine + slot] = capital;
                        corporations.Cash[corporation] += capital * Fixed.FromRatio(2, 100); // working cash: 2% of capital
                    }
                    est.AutomationDisplacement[e] = automation / Fixed.FromInt(lineCount);
                }
            }

            Calibrate(state); // STOPGAP(SG-025)

            // Start fully staffed where labour allows, as if every state's weekly job had run.
            for (int s = 0; s < state.States.Count; s++)
                Systems.Staffing.FillAtOnce(state, s);
            StartUnemployed(state);

            InitialiseMarkets(state);
            InitialiseServices(state);
            StartAtMarkupEquilibrium(state);
            GenerateAllocationRegimes(state);
            GenerateFiscalPolicies(state);
            SeedHouseholds(state); // STOPGAP(SG-025)
        }

        /// <summary>The rest of each labour force starts unemployed, its spells new.</summary>
        private static void StartUnemployed(SimState state)
        {
            for (int i = 0; i < state.Pops.Count; i++)
                state.Pops.Unemployed[i] = Systems.Labour.InLabourMarket(state.Pops.Occupation[i])
                    ? (int)Systems.Labour.LabourForceFromShares(state.Pops, i) - state.Pops.Employed[i]
                    : 0;
        }

        /// <summary>
        /// Allocation regimes (spec 9.7): the US and Europe use the market regime, China and
        /// Russia are state-guided. Test values for the other nations, from the nation id so no
        /// random draw shifts the rest of the world: every third nation (id divisible by 3) is
        /// state-guided, the rest market. State-guided nations start with the default priority
        /// list from <c>buildings.csv</c>.
        /// </summary>
        private static void GenerateAllocationRegimes(SimState state)
        {
            int buildings = state.Data.Buildings.Count;
            for (int n = 0; n < state.NationCount; n++)
            {
                bool guided = n < DataCounts.Majors
                    ? n == (int)Major.China || n == (int)Major.Russia
                    : n % 3 == 0;
                state.Nations.Regime[n] = guided ? AllocationRegime.StateGuided : AllocationRegime.Market;
                for (int b = 0; b < buildings; b++)
                    state.Nations.Priority[n * buildings + b] = (byte)(guided && state.Data.Buildings.DefaultPriority[b] ? 1 : 0);
            }
        }

        // Spec 13.1 and 8.5's 2037 starting values, in Major order (US, EU, China, Russia), percent.
        private static readonly int[] MajorIncomeTaxTop = { 40, 45, 45, 15 };
        private static readonly int[] MajorPayrollTax = { 15, 30, 25, 30 };
        private static readonly int[] MajorBenefitReplacement = { 40, 60, 20, 15 };
        private static readonly int[] MajorBenefitMonths = { 6, 12, 6, 6 };
        private static readonly int[] MajorPensionReplacement = { 40, 55, 30, 30 };

        /// <summary>
        /// Taxes, benefits and pensions (spec 13.1, 8.5): the majors' starting values; other
        /// nations copy China's or Russia's alternately by nation id (SPEC-031, a stopgap until
        /// SPEC-016's real start state, like SG-009).
        /// </summary>
        private static void GenerateFiscalPolicies(SimState state)
        {
            var nations = state.Nations;
            for (int n = 0; n < state.NationCount; n++)
            {
                int m = n < DataCounts.Majors ? n : (int)Major.China + n % 2;
                nations.IncomeTaxTopRate[n] = Fixed.FromRatio(MajorIncomeTaxTop[m], 100);
                nations.PayrollTaxRate[n] = Fixed.FromRatio(MajorPayrollTax[m], 100);
                nations.BenefitReplacement[n] = Fixed.FromRatio(MajorBenefitReplacement[m], 100);
                nations.BenefitMonths[n] = MajorBenefitMonths[m];
                nations.PensionReplacement[n] = Fixed.FromRatio(MajorPensionReplacement[m], 100);
            }
        }

        /// <summary>
        /// Prices for markup goods (spec 9.3) start where corporations' pricing would take them,
        /// not at reference: from reference, iterate every corporation's target price (inputs
        /// re-priced each round) until it settles, set each market to its sellers' average, and
        /// scale the stand-in buyer's base so it still takes the same quantity at that price.
        /// Starting at reference instead would move many prices by a third or more over two years,
        /// and the stand-in (which spends a fixed amount) would leave hundreds of markets short.
        /// </summary>
        private static void StartAtMarkupEquilibrium(SimState state)
        {
            var data = state.Data;
            var est = state.Establishments;
            var markets = state.Markets;
            int lines = data.Lines.Count;

            var weight = new Fixed[est.LineRowCount];
            for (int row = 0; row < est.LineRowCount; row++)
            {
                int line = row % lines, s = row / lines;
                int product = data.Lines.Output[line];
                if (data.Products.Pricing[product] != PricingRegime.Markup)
                    continue;
                est.Price[row] = data.Products.ReferencePrice[product] * data.Products.Batch[product];
                int e = s * data.Buildings.Count + data.Lines.Building[line];
                Fixed utilisation = Systems.Production.Utilisation(state, e);
                if (utilisation > Fixed.Zero)
                    Systems.Production.LineCost(state, e, line, utilisation, out weight[row], out _);
            }

            Systems.Contracts.IndexAllToMarket(state);
            Systems.Pricing.MeasureConcentration(state);
            for (int round = 0; round < MarkupEquilibriumRounds; round++)
            {
                for (int c = 0; c < state.Corporations.Count; c++)
                    Systems.Pricing.SetCorporationPrices(state, c, capped: false);
                Systems.Markets.AverageAskingPrices(state, weight);
                Systems.Contracts.IndexAllToMarket(state); // contracts start at the market price
            }

            for (int m = 0; m < markets.RegionalCount; m++)
            {
                int product = m % data.Products.Count;
                if (data.Products.Pricing[product] == PricingRegime.Markup && markets.StandInBase[m] != Fixed.Zero)
                    markets.StandInBase[m] = Fixed.MulDiv(markets.StandInBase[m], markets.Price[m],
                        Systems.Markets.ReferenceBatchPrice(state, m));
            }
        }

        /// <summary>Rounds of the markup equilibrium: enough that a further round moves no price by more than 0.1%.</summary>
        public const int MarkupEquilibriumRounds = 30;

        /// <summary>
        /// Prices at reference, input stocks at their target, and the stand-in buyer
        /// (STOPGAP(SG-012)) sized to take each market's starting surplus: a region's output
        /// less what its establishments use, at reference price; all of a state's housing. So
        /// markets start balanced wherever supply covers use, and prices hold until something
        /// changes.
        /// </summary>
        private static void InitialiseMarkets(SimState state)
        {
            var data = state.Data;
            var markets = state.Markets;
            var slots = data.StockSlots;
            int buildings = data.Buildings.Count;
            int productCount = data.Products.Count;

            for (int m = 0; m < markets.Count; m++)
                markets.Price[m] = Systems.Markets.ReferenceBatchPrice(state, m);
            for (int p = 0; p < productCount; p++)
                if (data.Products.Pricing[p] == PricingRegime.Benchmark)
                    markets.WorldPrice[p] = data.Products.ReferencePrice[p] * data.Products.Batch[p];

            var need = new Fixed[slots.MaxSlotsPerBuilding];
            var upkeep = new Fixed[slots.MaxSlotsPerBuilding];
            var capacity = new Fixed[slots.MaxLinesPerBuilding];
            for (int e = 0; e < state.Establishments.Count; e++)
            {
                Fixed utilisation = Systems.Production.Utilisation(state, e);
                if (utilisation < Fixed.Zero)
                    continue;
                System.Array.Clear(need, 0, need.Length);
                System.Array.Clear(upkeep, 0, upkeep.Length);
                Systems.Production.Needs(state, e, utilisation, need, upkeep, capacity);
                int s = e / buildings, b = e % buildings;
                for (int k = 0; k < slots.BuildingCount[b]; k++)
                    state.Establishments.InputStock[s * slots.TotalSlots + slots.BuildingStart[b] + k] =
                        (need[k] + upkeep[k]) * Systems.Production.InputStockDays;
            }

            var supply = new Fixed[state.Regions.Count * productCount];
            var use = new Fixed[state.Regions.Count * productCount];
            var flows = new Fixed[productCount];
            RegionalFlows(state, supply, use, flows);
            for (int cell = 0; cell < supply.Length; cell++)
                if (Systems.Markets.IsRegionalProduct(data.Products, cell % productCount))
                    markets.StandInBase[cell] = Fixed.Max(Fixed.Zero, supply[cell] - use[cell]);
            for (int m = 0; m < markets.Count; m++)
                markets.FillRatio[m] = Fixed.One; // as if yesterday every market cleared

            int housing = Systems.Markets.HousingProduct(data.Products);
            System.Array.Clear(markets.StandInBase, markets.RegionalCount, markets.Count - markets.RegionalCount); // so this can run again (SeedHouseholds)
            for (int e = 0; e < state.Establishments.Count; e++)
            {
                Fixed utilisation = Systems.Production.Utilisation(state, e);
                if (utilisation < Fixed.Zero)
                    continue;
                System.Array.Clear(flows, 0, flows.Length);
                Systems.Production.RunEstablishment(state, e, utilisation, flows);
                if (flows[housing] > Fixed.Zero)
                    markets.StandInBase[markets.RegionalCount + e / buildings] += flows[housing];
            }
        }

        /// <summary>
        /// Public provision shares by major (spec 4.2's defaults, *guesses* from OECD and WHO
        /// spending shares): healthcare and education, in <see cref="Major"/> order.
        /// </summary>
        private static readonly int[] MajorHealthcarePublicPercent = { 45, 80, 55, 65 };
        private static readonly int[] MajorEducationPublicPercent = { 85, 90, 85, 85 };

        /// <summary>
        /// Services (spec 4.2): prices at reference; public shares by nation (the majors' from the
        /// spec; the other nations take the majors' average, an *estimate* for the test world;
        /// administration always public, other categories private until policy levers in M2.5);
        /// and the stand-in buyer (SG-012) sized to take what firms leave of each state's capacity,
        /// or for digital categories of each region's, shared among its states by capacity.
        /// </summary>
        private static void InitialiseServices(SimState state)
        {
            var data = state.Data;
            var services = state.Services;
            int categories = data.ServiceCount, first = data.FirstService;
            int buildings = data.Buildings.Count;
            int healthcare = System.Array.IndexOf(data.Products.Id, "healthcare") - first;
            int education = System.Array.IndexOf(data.Products.Id, "education") - first;
            int administration = Systems.Services.AdministrationCategory(data);
            int averageHealthcare = 0, averageEducation = 0;
            for (int m = 0; m < DataCounts.Majors; m++)
            {
                averageHealthcare += MajorHealthcarePublicPercent[m];
                averageEducation += MajorEducationPublicPercent[m];
            }

            for (int r = 0; r < services.Count; r++)
            {
                int s = r / categories, c = r % categories;
                services.Price[r] = Systems.Services.ReferenceBatchPrice(data, c);
                services.Quality[r] = Fixed.One;
                int nation = state.States.Owner[s];
                Fixed share = Fixed.Zero;
                if (c == administration)
                    share = Fixed.One;
                else if (c == healthcare)
                    share = nation < DataCounts.Majors ? Fixed.FromRatio(MajorHealthcarePublicPercent[nation], 100) : Fixed.FromRatio(averageHealthcare, 100 * DataCounts.Majors);
                else if (c == education)
                    share = nation < DataCounts.Majors ? Fixed.FromRatio(MajorEducationPublicPercent[nation], 100) : Fixed.FromRatio(averageEducation, 100 * DataCounts.Majors);
                services.ProvisionPublicShare[r] = share;
            }

            // What each state makes and its firms use of each category.
            var made = new Fixed[services.Count];
            var used = new Fixed[services.Count];
            var flows = new Fixed[data.Products.Count];
            for (int e = 0; e < state.Establishments.Count; e++)
            {
                Fixed utilisation = Systems.Production.Utilisation(state, e);
                if (utilisation < Fixed.Zero)
                    continue;
                System.Array.Clear(flows, 0, flows.Length);
                Systems.Production.RunEstablishment(state, e, utilisation, flows);
                int rowStart = e / buildings * categories;
                for (int c = 0; c < categories; c++)
                {
                    if (flows[first + c] > Fixed.Zero)
                        made[rowStart + c] += flows[first + c];
                    else
                        used[rowStart + c] -= flows[first + c];
                }
            }

            // Stand-in: each pool's surplus, shared among its rows by what they make.
            int pools = (state.States.Count + state.Regions.Count) * categories;
            var poolMade = new Fixed[pools];
            var poolUsed = new Fixed[pools];
            for (int r = 0; r < services.Count; r++)
            {
                int pool = Systems.Services.Pool(state, r);
                poolMade[pool] += made[r];
                poolUsed[pool] += used[r];
            }
            var madeSoFar = new Fixed[pools];
            var givenSoFar = new Fixed[pools];
            System.Array.Clear(services.StandInBase, 0, services.Count); // so this can run again (SeedHouseholds)
            for (int r = 0; r < services.Count; r++)
            {
                int pool = Systems.Services.Pool(state, r);
                Fixed surplus = poolMade[pool] - poolUsed[pool];
                if (surplus <= Fixed.Zero || made[r] == Fixed.Zero)
                    continue;
                madeSoFar[pool] += made[r];
                Fixed upTo = Fixed.MulDiv(madeSoFar[pool], surplus, poolMade[pool]);
                services.StandInBase[r] = upTo - givenSoFar[pool];
                givenSoFar[pool] = upTo;
            }
        }

        /// <summary>Supply a region aims for, as a multiple of its establishments' use: a little spare.</summary>
        private static readonly Fixed SupplyHeadroom = Fixed.FromRatio(105, 100);
        /// <summary>
        /// A region × product counts as short below this share of its establishments' use. All
        /// of it: a market whose supply starts even slightly short has no stand-in buyer to
        /// give way (SG-012), and with nothing else bending to price it climbs to 5× reference.
        /// </summary>
        private static readonly Fixed ShortThreshold = Fixed.One;
        private const int MaxBalancePasses = 30;
        /// <summary>New producers a short region × product may get in states with spare labour.</summary>
        private const int MaxFallbacks = 3;
        /// <summary>Most a producer's capital grows in one pass, so labour competition can show up before it overshoots.</summary>
        private static readonly Fixed MaxGrowthPerPass = Fixed.FromInt(3);
        /// <summary>Producers staffed at least this well are grown; the rest lack workers.</summary>
        private static readonly Fixed HealthyUtilisation = Fixed.FromRatio(95, 100);

        /// <summary>
        /// True for the products traded in a region-wide market whose sellers and buyers are
        /// establishments: goods other than housing (a rent market per state), and the networks;
        /// for sizing, also the digital service categories, which clear region-wide (spec 4.2).
        /// The other services are local to a state.
        /// </summary>
        public static bool IsRegionalProduct(ProductTable products, int p) =>
            Systems.Markets.IsRegionalProduct(products, p) || products.IsDigital[p];

        /// <summary>
        /// Grows production so every region makes at least what its own establishments use of each
        /// regional product (<see cref="IsRegionalProduct"/>), plus <see cref="SupplyHeadroom"/>.
        /// Placement is random and sized by population, not by demand, and there is no trade
        /// between regions until M8, so without this a region could lack a producer of an input
        /// its industries need, or make far too little of it (industrial machinery, used as
        /// upkeep everywhere, came out 6.5× short). Growing one industry raises demand for its own
        /// inputs, so this repeats until nothing is short, measured at the utilisation staffing
        /// actually reaches. A region with no producer at all gets one in its most populous
        /// state, on the product's first line. Best effort: where labour runs out (small test
        /// worlds), a region stays short, and it stops after a fixed number of passes. Draws no
        /// randomness.
        /// </summary>
        private static void BalanceRegionalSupply(SimState state, Fixed[]? finalDemand)
        {
            var data = state.Data;
            var products = data.Products;
            var est = state.Establishments;
            int regions = state.Regions.Count;
            int productCount = products.Count;
            int buildings = data.Buildings.Count;
            int lines = data.Lines.Count;

            var supply = new Fixed[regions * productCount];
            var healthy = new Fixed[regions * productCount];
            var use = new Fixed[regions * productCount];
            var flows = new Fixed[productCount];
            var previous = new Fixed[regions * productCount];
            var noGain = new int[regions * productCount];
            var fallbacks = new int[regions * productCount];
            var largestState = LargestStatePerRegion(state);
            var spareLabour = new long[state.States.Count];

            for (int pass = 0; pass < MaxBalancePasses; pass++)
            {
                for (int s = 0; s < state.States.Count; s++)
                    Systems.Staffing.FillAtOnce(state, s);
                RegionalFlows(state, supply, use, flows, healthy);
                if (finalDemand != null)
                    for (int cell = 0; cell < use.Length; cell++)
                        use[cell] += finalDemand[cell];
                SpareLabour(state, spareLabour);

                bool changed = false;
                for (int r = 0; r < regions; r++)
                {
                    for (int p = 0; p < productCount; p++)
                    {
                        int cell = r * productCount + p;
                        if (!IsRegionalProduct(products, p) || use[cell] == Fixed.Zero || supply[cell] >= use[cell] * ShortThreshold)
                            continue;
                        Fixed wanted = use[cell] * SupplyHeadroom;
                        // A cell whose supply hasn't risen for 3 passes in a row can't hire where
                        // its producers are (one bad pass isn't enough: industries growing in the
                        // same states compete for the same workers). Its fallback is a new
                        // producer for the shortfall in the region's state with the most spare
                        // labour, at most MaxFallbacks times; after that it stays short.
                        if (pass > 0)
                            noGain[cell] = supply[cell] > previous[cell] ? 0 : noGain[cell] + 1;
                        if (noGain[cell] >= 3 || (supply[cell] > Fixed.Zero && healthy[cell] == Fixed.Zero))
                        {
                            if (fallbacks[cell] >= MaxFallbacks)
                                continue;
                            fallbacks[cell]++;
                            noGain[cell] = 0;
                            changed = true;
                            AddProducer(state, MostSpareLabour(state, r, spareLabour), p, wanted - supply[cell]);
                            continue;
                        }
                        if (supply[cell] == Fixed.Zero)
                        {
                            changed = true;
                            AddProducer(state, largestState[r], p, wanted);
                            continue;
                        }
                        // Grow only producers that are nearly fully staffed: capital added where
                        // the state has no workers left would never run.
                        changed = true;
                        Fixed factor = Fixed.Min(MaxGrowthPerPass, (healthy[cell] + wanted - supply[cell]) / healthy[cell]);
                        for (int s = 0; s < state.States.Count; s++)
                        {
                            if (state.States.Region[s] != r)
                                continue;
                            for (int l = 0; l < lines; l++)
                            {
                                int building = data.Lines.Building[l];
                                if (data.Lines.Output[l] != p || Systems.Production.Utilisation(state, s * buildings + building) < HealthyUtilisation)
                                    continue;
                                for (int slot = 0; slot < DataCounts.GenerationsPerLine; slot++)
                                {
                                    int k = (s * lines + l) * DataCounts.GenerationsPerLine + slot;
                                    Fixed added = est.Capital[k] * factor - est.Capital[k];
                                    est.Capital[k] += added;
                                    int corporation = state.States.Owner[s] * buildings + building;
                                    state.Corporations.Cash[corporation] += added * Fixed.FromRatio(2, 100);
                                }
                            }
                        }
                    }
                }
                if (!changed)
                    return;
                System.Array.Copy(supply, previous, supply.Length);
            }
        }

        /// <summary>
        /// Each region's daily production (<paramref name="supply"/>) and establishments' use
        /// (<paramref name="use"/>) of every product, region × product, at today's utilisation
        /// and reference prices. <paramref name="flows"/> is scratch, one entry per product.
        /// </summary>
        public static void RegionalFlows(SimState state, Fixed[] supply, Fixed[] use, Fixed[] flows) =>
            RegionalFlows(state, supply, use, flows, null);

        /// <summary>As above; <paramref name="healthy"/>, if given, gets the supply from establishments staffed to at least <see cref="HealthyUtilisation"/>.</summary>
        private static void RegionalFlows(SimState state, Fixed[] supply, Fixed[] use, Fixed[] flows, Fixed[]? healthy)
        {
            int productCount = state.Data.Products.Count;
            int buildings = state.Data.Buildings.Count;
            System.Array.Clear(supply, 0, supply.Length);
            System.Array.Clear(use, 0, use.Length);
            if (healthy != null)
                System.Array.Clear(healthy, 0, healthy.Length);
            for (int e = 0; e < state.Establishments.Count; e++)
            {
                Fixed utilisation = Systems.Production.Utilisation(state, e);
                if (utilisation < Fixed.Zero)
                    continue;
                System.Array.Clear(flows, 0, flows.Length);
                Systems.Production.RunEstablishment(state, e, utilisation, flows);
                int r = state.States.Region[e / buildings];
                for (int p = 0; p < productCount; p++)
                {
                    if (flows[p] > Fixed.Zero)
                    {
                        supply[r * productCount + p] += flows[p];
                        if (healthy != null && utilisation >= HealthyUtilisation)
                            healthy[r * productCount + p] += flows[p];
                    }
                    else
                        use[r * productCount + p] -= flows[p];
                }
            }
        }

        /// <summary>
        /// Gives <paramref name="stateId"/> enough capital on the first line making
        /// <paramref name="product"/> (base generation) to produce <paramref name="quantity"/> a
        /// day at full staffing and no augmentation. Automation is the establishment's existing
        /// displacement, already set for every building.
        /// </summary>
        private static void AddProducer(SimState state, int stateId, int product, Fixed quantity)
        {
            var data = state.Data;
            int line = 0;
            while (data.Lines.Output[line] != product)
                line++;
            int slot = BaseGenerationSlot(data, line);
            int g = data.Lines.GenerationStart[line] + slot;
            Fixed levels = quantity / data.Recipes.OutputQty[g];
            Fixed capital = levels * data.CapitalClasses.Kappa[data.Lines.CapitalClass[line]]
                * Fixed.FromInt(CapitalClassTable.MoneyUnitsPerLevelYear);
            int building = data.Lines.Building[line];
            state.Establishments.Capital[(stateId * data.Lines.Count + line) * DataCounts.GenerationsPerLine + slot] += capital;
            state.Corporations.Cash[state.States.Owner[stateId] * data.Buildings.Count + building] += capital * Fixed.FromRatio(2, 100);
        }

        /// <summary>Each state's working-age people not employed by any establishment.</summary>
        private static void SpareLabour(SimState state, long[] spare)
        {
            var pops = state.Pops;
            for (int s = 0; s < state.States.Count; s++)
            {
                long labour = 0;
                for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                    labour += Systems.Labour.LabourForceFromShares(state.Pops, i);
                int buildings = state.Data.Buildings.Count;
                for (int k = s * buildings * DataCounts.Occupations; k < (s + 1) * buildings * DataCounts.Occupations; k++)
                    labour -= state.Establishments.Staff[k];
                spare[s] = labour;
            }
        }

        /// <summary>The state in <paramref name="region"/> with the most spare labour (lowest id on a tie).</summary>
        private static int MostSpareLabour(SimState state, int region, long[] spare)
        {
            int best = -1;
            for (int s = 0; s < state.States.Count; s++)
                if (state.States.Region[s] == region && (best < 0 || spare[s] > spare[best]))
                    best = s;
            return best;
        }

        /// <summary>The most populous state of each region (lowest id on a tie); -1 for an empty region.</summary>
        private static int[] LargestStatePerRegion(SimState state)
        {
            var largest = new int[state.Regions.Count];
            var people = new long[state.Regions.Count];
            for (int r = 0; r < largest.Length; r++)
                largest[r] = -1;
            for (int s = 0; s < state.States.Count; s++)
            {
                long total = 0;
                for (int i = state.States.PopStart[s]; i < state.States.PopStart[s] + state.States.PopCount[s]; i++)
                    total += state.Pops.Size[i];
                int r = state.States.Region[s];
                if (largest[r] < 0 || total > people[r])
                {
                    largest[r] = s;
                    people[r] = total;
                }
            }
            return largest;
        }

        private static int BaseGenerationSlot(StaticData data, int line)
        {
            int start = data.Lines.GenerationStart[line];
            for (int g = 0; g < data.Lines.GenerationCount[line]; g++)
                if (data.Generations.IsBase[start + g])
                    return g;
            throw new System.InvalidOperationException($"line {data.Lines.Id[line]} has no base generation");
        }

        private static int PickOwner(SimRandom random, TestWorldConfig config)
        {
            int majorTotal = DataCounts.Majors * config.MajorStateWeight;
            int pick = random.NextInt(majorTotal + config.NationCount - DataCounts.Majors);
            return pick < majorTotal ? pick / config.MajorStateWeight : DataCounts.Majors + (pick - majorTotal);
        }

        private static int PickRegion(SimRandom random, int owner)
        {
            switch (owner)
            {
                case (int)Major.UnitedStates: return UnitedStatesRegions[random.NextInt(UnitedStatesRegions.Length)];
                case (int)Major.Europe: return EuropeRegions[random.NextInt(EuropeRegions.Length)];
                case (int)Major.China: return ChinaRegions[random.NextInt(ChinaRegions.Length)];
                case (int)Major.Russia: return RussiaRegions[random.NextInt(RussiaRegions.Length)];
                default: return OtherRegions[(owner - DataCounts.Majors) % OtherRegions.Length];
            }
        }

        /// <summary>
        /// Rejects configs that would generate nonsense, including values that would silently
        /// wrap when cast to the byte and short pop arrays.
        /// </summary>
        private static void Validate(TestWorldConfig c)
        {
            Require(c.ProvinceCount >= 1, "ProvinceCount must be at least 1.");
            Require(c.NationCount >= DataCounts.Majors, "NationCount must be at least 4 (the majors).");
            Require(c.MinProvincesPerState >= 1 && c.MinProvincesPerState <= c.MaxProvincesPerState,
                "Provinces per state need 1 <= Min <= Max.");
            Require(c.MinIdentityGroups >= 1 && c.MinIdentityGroups <= c.MaxIdentityGroups,
                "Identity groups per province need 1 <= Min <= Max.");
            Require(c.NativeGroupMultiplier >= 1 && c.NativeGroupMultiplier <= 100, "NativeGroupMultiplier must be 1 to 100.");
            Require(c.MinGroupSize >= 0 && c.MinGroupSize <= c.MaxGroupSize
                && (long)c.MaxGroupSize * c.NativeGroupMultiplier <= int.MaxValue,
                "Group size needs 0 <= Min <= Max, and Max × NativeGroupMultiplier must fit an int.");
            Require(c.MajorStateWeight >= 1, "MajorStateWeight must be at least 1.");
            Require(c.ReligionCount >= 1 && c.ReligionCount <= byte.MaxValue + 1, "ReligionCount must fit a byte (1 to 256).");
            Require(c.CultureCount >= 1 && c.CultureCount <= short.MaxValue + 1, "CultureCount must fit a short (1 to 32,768).");
            Require(c.LanguageCount >= 1 && c.LanguageCount <= short.MaxValue + 1, "LanguageCount must fit a short (1 to 32,768).");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new System.ArgumentException(message, "config");
        }

        /// <summary>Uniform integer in [min, max], both inclusive.</summary>
        private static int RandomBetween(SimRandom random, int min, int max) =>
            min + random.NextInt(max - min + 1);

        /// <summary>Uniform value in [0, 10] at Fixed precision.</summary>
        private static Fixed RandomScale(SimRandom random) =>
            Fixed.FromRaw((long)random.NextBelow((ulong)(10 * Fixed.Scale + 1)));
    }
}
