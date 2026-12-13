namespace Sim.Core.Stores
{
    /// <summary>
    /// Corporations (Phase 1 spec section 6). Until named corporations arrive (M4) there is one
    /// domestic sector corporation per building type per nation (D5 in docs/phase1-plan.md),
    /// with id nation × building-type count + building type, owning that nation's
    /// establishments of that type.
    /// </summary>
    public sealed class CorporationStore
    {
        /// <summary>Number of corporations. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>The nation the corporation is based in.</summary>
        public readonly int[] HomeNation;
        /// <summary>Money units. Can go negative until loans arrive (M4).</summary>
        public readonly Fixed[] Cash;

        public CorporationStore(int count)
        {
            Count = count;
            HomeNation = new int[count];
            Cash = new Fixed[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Corporations.HomeNation", HomeNation);
            visitor.Array("Corporations.Cash", Cash);
        }
    }
}
