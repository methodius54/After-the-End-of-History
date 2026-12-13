namespace Sim.Core.Stores
{
    /// <summary>
    /// Per-state data, one array element per state id. Each state owns a contiguous range of
    /// provinces, and through them a contiguous range of pops.
    /// </summary>
    public sealed class StateStore
    {
        /// <summary>Number of states. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>Owning nation index.</summary>
        public readonly int[] Owner;
        public readonly int[] ProvinceStart;
        public readonly int[] ProvinceCount;
        /// <summary>First pop of the state's first province. Redundant with the province ranges, kept for staggered jobs.</summary>
        public readonly int[] PopStart;
        public readonly int[] PopCount;

        public StateStore(int count)
        {
            Count = count;
            Owner = new int[count];
            ProvinceStart = new int[count];
            ProvinceCount = new int[count];
            PopStart = new int[count];
            PopCount = new int[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("States.Owner", Owner);
            visitor.Array("States.ProvinceStart", ProvinceStart);
            visitor.Array("States.ProvinceCount", ProvinceCount);
            visitor.Array("States.PopStart", PopStart);
            visitor.Array("States.PopCount", PopCount);
        }
    }
}
