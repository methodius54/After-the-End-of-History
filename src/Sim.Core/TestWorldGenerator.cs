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
    public static class TestWorldGenerator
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
                var working = Fixed.FromRaw(RandomBetween(random, 4_500, 5_500));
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
            GenerateEstablishments(state, random, config);
            return state;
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

            // Start fully staffed where labour allows, as if every state's weekly job had run.
            for (int s = 0; s < state.States.Count; s++)
                Systems.Staffing.WeeklyState(state, s);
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
