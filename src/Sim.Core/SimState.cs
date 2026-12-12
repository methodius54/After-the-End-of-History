using System;

namespace Sim.Core
{
    /// <summary>
    /// The complete simulation state, stored as structure-of-arrays: one array per field,
    /// indexed by entity id (architecture rule 4). Entities refer to each other by index.
    /// Everything the sim needs to continue lives here. Every field is also listed in
    /// <see cref="SimStateFields.Visit"/>, which the state hash, the save and the load share.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Layout:</b> pops are stored contiguously by province, and provinces contiguously by
    /// state. So province p owns pops [ProvincePopStart[p], ProvincePopStart[p] + ProvincePopCount[p]),
    /// and state s owns provinces and pops in the same way. Staggered jobs walk one state's
    /// pops as a single contiguous slice.
    /// </para>
    /// <para>
    /// <b>Java contrast:</b> <c>readonly</c> on an array field is like Java's <c>final</c>:
    /// the field always points at the same array, but the elements can change. Public fields
    /// rather than properties are deliberate here: they're plain data, and a property wrapper
    /// would add nothing.
    /// </para>
    /// <para>
    /// Entity counts are fixed in Phase 0 (no pops are created or removed).
    /// </para>
    /// </remarks>
    public sealed class SimState
    {
        public readonly int NationCount;
        public readonly int StateCount;
        public readonly int ProvinceCount;
        public readonly int PopCount;

        /// <summary>Days since the start date. Tick 0 is the first day.</summary>
        public int Tick;

        /// <summary>The sim's only random number generator.</summary>
        public readonly SimRandom Random;

        // ---- States ----

        /// <summary>Owning nation index.</summary>
        public readonly int[] StateOwner;
        public readonly int[] StateProvinceStart;
        public readonly int[] StateProvinceCount;
        /// <summary>First pop of the state's first province. Redundant with the province ranges, kept for staggered jobs.</summary>
        public readonly int[] StatePopStart;
        public readonly int[] StatePopCount;

        // ---- Provinces ----

        /// <summary>Owning state index.</summary>
        public readonly int[] ProvinceState;
        public readonly int[] ProvincePopStart;
        public readonly int[] ProvincePopCount;

        // STOPGAP(SG-005): placeholder field for the synthetic daily job. See docs/stopgaps.md.
        public readonly Fixed[] ProvinceScratch;

        // ---- Pops ----

        /// <summary>Province index the pop lives in.</summary>
        public readonly int[] PopProvince;
        /// <summary>Number of people.</summary>
        public readonly int[] PopSize;
        /// <summary>Job class (one of nine types).</summary>
        public readonly byte[] PopType;
        public readonly short[] PopCulture;
        public readonly short[] PopLanguage;
        public readonly byte[] PopReligion;
        /// <summary>0 young, 1 working, 2 retired.</summary>
        public readonly byte[] PopAgeBand;
        /// <summary>0 low, 1 mid, 2 high.</summary>
        public readonly byte[] PopEducation;
        /// <summary>0 to 10 scale.</summary>
        public readonly Fixed[] PopWealth;
        /// <summary>0 to 10 scale.</summary>
        public readonly Fixed[] PopMilitancy;
        /// <summary>0 to 10 scale.</summary>
        public readonly Fixed[] PopConsciousness;

        /// <summary>Allocates every array at its final size. All values start at zero.</summary>
        public SimState(int nationCount, int stateCount, int provinceCount, int popCount, SimRandom random)
        {
            if (nationCount <= 0 || stateCount <= 0 || provinceCount <= 0 || popCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(nationCount), "Entity counts must be positive.");

            NationCount = nationCount;
            StateCount = stateCount;
            ProvinceCount = provinceCount;
            PopCount = popCount;
            Random = random ?? throw new ArgumentNullException(nameof(random));

            StateOwner = new int[stateCount];
            StateProvinceStart = new int[stateCount];
            StateProvinceCount = new int[stateCount];
            StatePopStart = new int[stateCount];
            StatePopCount = new int[stateCount];

            ProvinceState = new int[provinceCount];
            ProvincePopStart = new int[provinceCount];
            ProvincePopCount = new int[provinceCount];
            ProvinceScratch = new Fixed[provinceCount];

            PopProvince = new int[popCount];
            PopSize = new int[popCount];
            PopType = new byte[popCount];
            PopCulture = new short[popCount];
            PopLanguage = new short[popCount];
            PopReligion = new byte[popCount];
            PopAgeBand = new byte[popCount];
            PopEducation = new byte[popCount];
            PopWealth = new Fixed[popCount];
            PopMilitancy = new Fixed[popCount];
            PopConsciousness = new Fixed[popCount];
        }
    }
}
