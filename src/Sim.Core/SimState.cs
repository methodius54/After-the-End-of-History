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

        public readonly RegionStore Regions;
        public readonly StateStore States;
        public readonly ProvinceStore Provinces;
        public readonly PopStore Pops;
        public readonly SlotStore Slots;

        /// <summary>Allocates every array at its final size. All values start at zero.</summary>
        public SimState(in SimStateCounts counts, SimRandom random)
        {
            if (counts.Nations <= 0 || counts.Regions <= 0 || counts.States <= 0 || counts.Provinces <= 0
                || counts.Pops <= 0 || counts.Slots <= 0)
                throw new ArgumentOutOfRangeException(nameof(counts), "Entity counts must be positive.");

            NationCount = counts.Nations;
            Random = random ?? throw new ArgumentNullException(nameof(random));
            Regions = new RegionStore(counts.Regions);
            States = new StateStore(counts.States);
            Provinces = new ProvinceStore(counts.Provinces);
            Pops = new PopStore(counts.Pops);
            Slots = new SlotStore(counts.Slots);
        }

        /// <summary>The entity counts this state was built with.</summary>
        public SimStateCounts Counts => new SimStateCounts(NationCount, Regions.Count, States.Count, Provinces.Count, Pops.Count, Slots.Count);
    }

    /// <summary>
    /// How many of each entity a <see cref="SimState"/> holds. Fixed for the state's lifetime;
    /// saves store them in their header.
    /// </summary>
    /// <remarks>
    /// <b>C# note:</b> a small <c>readonly struct</c> passed with <c>in</c> (by read-only
    /// reference), so six numbers travel together without allocating an object.
    /// </remarks>
    public readonly struct SimStateCounts
    {
        public readonly int Nations;
        public readonly int Regions;
        public readonly int States;
        public readonly int Provinces;
        public readonly int Pops;
        public readonly int Slots;

        public SimStateCounts(int nations, int regions, int states, int provinces, int pops, int slots)
        {
            Nations = nations;
            Regions = regions;
            States = states;
            Provinces = provinces;
            Pops = pops;
            Slots = slots;
        }
    }
}
