namespace Sim.Core.Stores
{
    /// <summary>What kind of place a market region is. Only Earth regions exist in Phase 1.</summary>
    public enum RegionKind : byte
    {
        Earth,
        // Orbital, Lunar, ... later: the trade graph must not assume every node is on Earth (spec section 3 hooks).
    }

    /// <summary>
    /// Market regions: one price zone each (Phase 1 spec section 3; SPEC-009 section 1).
    /// 26 on Earth in Phase 1. States belong to one region each (<see cref="StateStore.Region"/>).
    /// </summary>
    public sealed class RegionStore
    {
        /// <summary>Number of regions. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>The region's node kind: a hook for space, always <see cref="RegionKind.Earth"/> in Phase 1.</summary>
        public readonly RegionKind[] Kind;

        public RegionStore(int count)
        {
            Count = count;
            Kind = new RegionKind[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Regions.Kind", Kind);
        }
    }
}
