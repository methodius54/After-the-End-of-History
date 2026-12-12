using System.Collections.Generic;

namespace Sim.Core
{
    /// <summary>Size and shape of a generated test world. Defaults match the Phase 0 target.</summary>
    public sealed class TestWorldConfig
    {
        public int ProvinceCount = 3_000;
        public int NationCount = 50;
        public int MinProvincesPerState = 3;
        public int MaxProvincesPerState = 9;
        public int MinPopsPerProvince = 15;
        public int MaxPopsPerProvince = 45;
        public int MinPopSize = 1_000;
        public int MaxPopSize = 200_000;
        public int PopTypeCount = 9;
        public int CultureCount = 120;
        public int LanguageCount = 100;
        public int ReligionCount = 12;
        /// <summary>Chance that a pop's culture and language come from the owning nation rather than at random.</summary>
        public Fixed NativeShare = Fixed.FromRatio(9, 10);
    }

    /// <summary>
    /// Builds a random but fully deterministic world for tests and benchmarks: the same seed
    /// and config always give the same state. All randomness comes from the sim's own
    /// <see cref="SimRandom"/>, drawn in a fixed order, and the sim continues from that RNG.
    /// </summary>
    /// <remarks>
    /// Not a real scenario: the numbers have plausible sizes but no geography or history.
    /// Generation runs once, outside the tick, so it may allocate.
    /// </remarks>
    public static class TestWorldGenerator
    {
        public static SimState Generate(ulong seed) => Generate(seed, new TestWorldConfig());

        public static SimState Generate(ulong seed, TestWorldConfig config)
        {
            var random = SimRandom.FromSeed(seed);

            // Pass 1: structure. Group provinces into states and give each province a pop count.
            // List<T> is like Java's ArrayList; fine here, since this isn't tick code.
            var provincesPerState = new List<int>();
            var stateOwners = new List<int>();
            int assigned = 0;
            while (assigned < config.ProvinceCount)
            {
                int size = RandomBetween(random, config.MinProvincesPerState, config.MaxProvincesPerState);
                if (size > config.ProvinceCount - assigned)
                    size = config.ProvinceCount - assigned; // last state takes the remainder
                provincesPerState.Add(size);
                stateOwners.Add(random.NextInt(config.NationCount));
                assigned += size;
            }

            var popsPerProvince = new int[config.ProvinceCount];
            int popCount = 0;
            for (int p = 0; p < config.ProvinceCount; p++)
            {
                popsPerProvince[p] = RandomBetween(random, config.MinPopsPerProvince, config.MaxPopsPerProvince);
                popCount += popsPerProvince[p];
            }

            var state = new SimState(config.NationCount, provincesPerState.Count, config.ProvinceCount, popCount, random);

            // Pass 2: fill ranges. Provinces and pops are laid out contiguously in state order.
            int province = 0;
            int pop = 0;
            for (int s = 0; s < state.StateCount; s++)
            {
                state.StateOwner[s] = stateOwners[s];
                state.StateProvinceStart[s] = province;
                state.StateProvinceCount[s] = provincesPerState[s];
                state.StatePopStart[s] = pop;

                for (int i = 0; i < provincesPerState[s]; i++, province++)
                {
                    state.ProvinceState[province] = s;
                    state.ProvincePopStart[province] = pop;
                    state.ProvincePopCount[province] = popsPerProvince[province];

                    for (int j = 0; j < popsPerProvince[province]; j++, pop++)
                        state.PopProvince[pop] = province;
                }

                state.StatePopCount[s] = pop - state.StatePopStart[s];
            }

            // Pass 3: pop attributes, in pop order.
            for (int i = 0; i < popCount; i++)
            {
                int nation = state.StateOwner[state.ProvinceState[state.PopProvince[i]]];

                state.PopSize[i] = RandomBetween(random, config.MinPopSize, config.MaxPopSize);
                state.PopType[i] = (byte)random.NextInt(config.PopTypeCount);
                state.PopCulture[i] = (short)(random.Chance(config.NativeShare)
                    ? nation % config.CultureCount
                    : random.NextInt(config.CultureCount));
                state.PopLanguage[i] = (short)(random.Chance(config.NativeShare)
                    ? nation % config.LanguageCount
                    : random.NextInt(config.LanguageCount));
                state.PopReligion[i] = (byte)random.NextInt(config.ReligionCount);
                state.PopAgeBand[i] = (byte)random.NextInt(3);
                state.PopEducation[i] = (byte)random.NextInt(3);
                state.PopWealth[i] = RandomScale(random);
                state.PopMilitancy[i] = RandomScale(random);
                state.PopConsciousness[i] = RandomScale(random);
            }

            return state;
        }

        /// <summary>Uniform integer in [min, max], both inclusive.</summary>
        private static int RandomBetween(SimRandom random, int min, int max) =>
            min + random.NextInt(max - min + 1);

        /// <summary>Uniform value in [0, 10] at Fixed precision.</summary>
        private static Fixed RandomScale(SimRandom random) =>
            Fixed.FromRaw((long)random.NextBelow((ulong)(10 * Fixed.Scale + 1)));
    }
}
