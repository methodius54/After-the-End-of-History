namespace Sim.Core.Stores
{
    /// <summary>
    /// Player slots (Phase 1 spec section 18): each slot controls one nation, or later one
    /// chartered corporation. Commands carry their slot, and their validation checks that the
    /// target belongs to the slot's nation. Hotjoin and leaving switch <see cref="IsHuman"/>;
    /// AI nations issue commands through the same path.
    /// </summary>
    public sealed class SlotStore
    {
        /// <summary>Number of slots. Fixed for the state's lifetime.</summary>
        public readonly int Count;

        /// <summary>The nation the slot controls, or -1 if it controls a corporation.</summary>
        public readonly int[] Nation;
        /// <summary>The corporation the slot controls, or -1. Always -1 in Phase 1 (a hook for chartered corporations).</summary>
        public readonly int[] Corporation;
        /// <summary>
        /// 1 while a human plays the slot, 0 while the AI runs it. A byte rather than a bool, so
        /// a save can only hold the two values the layout check accepts.
        /// </summary>
        public readonly byte[] IsHuman;

        public SlotStore(int count)
        {
            Count = count;
            Nation = new int[count];
            Corporation = new int[count];
            IsHuman = new byte[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Slots.Nation", Nation);
            visitor.Array("Slots.Corporation", Corporation);
            visitor.Array("Slots.IsHuman", IsHuman);
        }
    }
}
