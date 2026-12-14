namespace Sim.Core
{
    /// <summary>
    /// Receives each <see cref="SimState"/> field in turn from <see cref="SimStateFields.Visit"/>.
    /// The state hash, the save writer and the save reader are each one of these.
    /// </summary>
    /// <remarks>
    /// Implemented by structs and passed by <c>ref</c> with a generic constraint, so calls are
    /// direct (no boxing, no virtual dispatch) and visiting allocates nothing. Java can't do
    /// this: its generics erase types and only work with objects.
    /// </remarks>
    public interface IStateFieldVisitor
    {
        /// <summary>An entity count. Fixed for the state's lifetime: readers check it, they don't change it.</summary>
        void Count(string name, int value);

        /// <summary>The tick counter. By ref, so a reader can set it.</summary>
        void Tick(ref int tick);

        /// <summary>The RNG. A reader restores its state in place.</summary>
        void Random(SimRandom random);

        /// <summary>
        /// One array. Its length is fixed by the counts; a reader fills its elements.
        /// <c>unmanaged</c> means T is a plain value type with no references inside, so the
        /// array can be viewed as raw bytes.
        /// </summary>
        void Array<T>(string name, T[] array) where T : unmanaged;
    }

    /// <summary>
    /// The single list of every <see cref="SimState"/> field, in a fixed order: the scalars here,
    /// the arrays through each store's <c>VisitArrays</c>. The state hash, the save and the load
    /// all go through <see cref="Visit"/>, so a field listed is hashed, saved and loaded, and a
    /// field missing is missing from all three (which <c>SaveTests.Visit_CoversEverySimStateField</c>
    /// catches).
    /// </summary>
    /// <remarks>
    /// The order is part of the save format and the hash: append new fields at the end of
    /// their group and bump the save version. Adding a field is a minor version bump only if
    /// the reader can fill a default for older saves; see <c>SaveGame</c>.
    /// </remarks>
    public static class SimStateFields
    {
        public static void Visit<TVisitor>(SimState state, ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            // Counts, tick and RNG first, then each store's arrays. The order is part of the
            // save format and the hash: a new store goes at the end, and a new array at the end
            // of its store's VisitArrays, with a save version bump.
            visitor.Count(nameof(SimState.NationCount), state.NationCount);
            visitor.Count("Regions.Count", state.Regions.Count);
            visitor.Count("States.Count", state.States.Count);
            visitor.Count("Provinces.Count", state.Provinces.Count);
            visitor.Count("Pops.Count", state.Pops.Count);
            visitor.Count("Slots.Count", state.Slots.Count);
            visitor.Count("Corporations.Count", state.Corporations.Count);
            visitor.Count("Establishments.Count", state.Establishments.Count);
            visitor.Count("Establishments.LineRowCount", state.Establishments.LineRowCount);
            visitor.Count("Establishments.StockRowCount", state.Establishments.StockRowCount);
            visitor.Count("Markets.Count", state.Markets.Count);
            visitor.Count("Markets.RegionalCount", state.Markets.RegionalCount);
            visitor.Tick(ref state.Tick);
            visitor.Random(state.Random);

            state.Regions.VisitArrays(ref visitor);
            state.States.VisitArrays(ref visitor);
            state.Provinces.VisitArrays(ref visitor);
            state.Pops.VisitArrays(ref visitor);
            state.Slots.VisitArrays(ref visitor);
            state.Corporations.VisitArrays(ref visitor);
            state.Establishments.VisitArrays(ref visitor);
            state.Markets.VisitArrays(ref visitor);
            state.Nations.VisitArrays(ref visitor);
            state.Services.VisitArrays(ref visitor);
        }
    }
}
