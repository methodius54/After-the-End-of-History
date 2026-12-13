using System;
using Sim.Core.Stores;

namespace Sim.Core
{
    /// <summary>
    /// The complete simulation state, stored as structure-of-arrays: one array per field,
    /// indexed by entity id (architecture rule 4). Entities refer to each other by index.
    /// Everything the sim needs to continue lives here. The arrays live in stores (one class
    /// per entity kind or system, in <c>Sim.Core.Stores</c>), each listing its arrays in its
    /// own <c>VisitArrays</c>; <see cref="SimStateFields.Visit"/> calls them in a fixed order
    /// and feeds the state hash, the save and the load.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Layout:</b> pops are stored contiguously by province, and provinces contiguously by
    /// state. So province p owns pops [Provinces.PopStart[p], Provinces.PopStart[p] + Provinces.PopCount[p]),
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

        /// <summary>Days since the start date. Tick 0 is the first day.</summary>
        public int Tick;

        /// <summary>The sim's only random number generator.</summary>
        public readonly SimRandom Random;

        // ---- Stores: one per entity kind or system, each with its own arrays and VisitArrays ----

        public readonly StateStore States;
        public readonly ProvinceStore Provinces;
        public readonly PopStore Pops;

        /// <summary>Allocates every array at its final size. All values start at zero.</summary>
        public SimState(int nationCount, int stateCount, int provinceCount, int popCount, SimRandom random)
        {
            if (nationCount <= 0 || stateCount <= 0 || provinceCount <= 0 || popCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(nationCount), "Entity counts must be positive.");

            NationCount = nationCount;
            Random = random ?? throw new ArgumentNullException(nameof(random));
            States = new StateStore(stateCount);
            Provinces = new ProvinceStore(provinceCount);
            Pops = new PopStore(popCount);
        }
    }
}
