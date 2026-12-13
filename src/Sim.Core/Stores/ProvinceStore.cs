namespace Sim.Core.Stores
{
    /// <summary>
    /// Per-province data, one array element per province id. Provinces are contiguous by state,
    /// and each owns a contiguous range of pops.
    /// </summary>
    public sealed class ProvinceStore
    {
        /// <summary>Number of provinces. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>Owning state index.</summary>
        public readonly int[] State;
        public readonly int[] PopStart;
        public readonly int[] PopCount;

        // STOPGAP(SG-005): placeholder field for the synthetic daily job. See docs/stopgaps.md.
        public readonly Fixed[] Scratch;

        public ProvinceStore(int count)
        {
            Count = count;
            State = new int[count];
            PopStart = new int[count];
            PopCount = new int[count];
            Scratch = new Fixed[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Provinces.State", State);
            visitor.Array("Provinces.PopStart", PopStart);
            visitor.Array("Provinces.PopCount", PopCount);
            visitor.Array("Provinces.Scratch", Scratch); // STOPGAP(SG-005): remove with the field.
        }
    }
}
