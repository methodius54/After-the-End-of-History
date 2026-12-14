namespace Sim.Core.Stores
{
    /// <summary>How a nation allocates a good in short supply (Phase 1 spec 9.7).</summary>
    public enum AllocationRegime : byte
    {
        /// <summary>Contract buyers first, then spot buyers by price (US, Europe, Japan, India).</summary>
        Market,
        /// <summary>A standing priority list of strategic sectors first, then everyone else (China, Russia, Gulf monarchies).</summary>
        StateGuided,
        /// <summary>
        /// The state sets prices and a full priority order. No nation starts planned and nothing
        /// switches regime yet: STOPGAP(SG-018) allocates it like <see cref="StateGuided"/> and
        /// leaves prices free until reforms and price controls exist.
        /// </summary>
        Planned,
    }

    /// <summary>
    /// Nations (Phase 1 spec section 3, "Nation"). Only the allocation fields exist so far;
    /// policies, budgets and the rest arrive with their systems.
    /// </summary>
    public sealed class NationStore
    {
        /// <summary>The nation's allocation regime (spec: <c>Nation.AllocationRegime</c>).</summary>
        public readonly AllocationRegime[] Regime;
        /// <summary>
        /// The nation's priority list (spec: <c>Nation.PriorityList</c>), by building type:
        /// [nation × building-type count + building], 1 if establishments of that type are served
        /// first when a good is short. Read only under the state-guided and planned regimes.
        /// </summary>
        public readonly byte[] Priority;

        public NationStore(int count, int buildingCount)
        {
            Regime = new AllocationRegime[count];
            Priority = new byte[count * buildingCount];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Nations.Regime", Regime);
            visitor.Array("Nations.Priority", Priority);
        }
    }
}
