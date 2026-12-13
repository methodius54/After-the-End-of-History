namespace Sim.Core.Stores
{
    /// <summary>
    /// Per-pop data, one array element per pop id. Pops are contiguous by province.
    /// </summary>
    public sealed class PopStore
    {
        /// <summary>Number of pops. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>Province index the pop lives in.</summary>
        public readonly int[] Province;
        /// <summary>Number of people.</summary>
        public readonly int[] Size;
        /// <summary>Job class (one of nine types).</summary>
        public readonly byte[] Type;
        public readonly short[] Culture;
        public readonly short[] Language;
        public readonly byte[] Religion;
        /// <summary>0 young, 1 working, 2 retired.</summary>
        public readonly byte[] AgeBand;
        /// <summary>0 low, 1 mid, 2 high.</summary>
        public readonly byte[] Education;
        /// <summary>0 to 10 scale.</summary>
        public readonly Fixed[] Wealth;
        /// <summary>0 to 10 scale.</summary>
        public readonly Fixed[] Militancy;
        /// <summary>0 to 10 scale.</summary>
        public readonly Fixed[] Consciousness;

        public PopStore(int count)
        {
            Count = count;
            Province = new int[count];
            Size = new int[count];
            Type = new byte[count];
            Culture = new short[count];
            Language = new short[count];
            Religion = new byte[count];
            AgeBand = new byte[count];
            Education = new byte[count];
            Wealth = new Fixed[count];
            Militancy = new Fixed[count];
            Consciousness = new Fixed[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Pops.Province", Province);
            visitor.Array("Pops.Size", Size);
            visitor.Array("Pops.Type", Type);
            visitor.Array("Pops.Culture", Culture);
            visitor.Array("Pops.Language", Language);
            visitor.Array("Pops.Religion", Religion);
            visitor.Array("Pops.AgeBand", AgeBand);
            visitor.Array("Pops.Education", Education);
            visitor.Array("Pops.Wealth", Wealth);
            visitor.Array("Pops.Militancy", Militancy);
            visitor.Array("Pops.Consciousness", Consciousness);
        }
    }
}
