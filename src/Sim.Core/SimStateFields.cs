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
    /// The single list of every <see cref="SimState"/> field, in a fixed order. The state hash,
    /// the save and the load all go through <see cref="Visit"/>, so a field added here is hashed,
    /// saved and loaded, and a field missing here is missing from all three (which
    /// <c>SimStateFieldsTests</c> catches).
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
            visitor.Count(nameof(SimState.NationCount), state.NationCount);
            visitor.Count(nameof(SimState.StateCount), state.StateCount);
            visitor.Count(nameof(SimState.ProvinceCount), state.ProvinceCount);
            visitor.Count(nameof(SimState.PopCount), state.PopCount);
            visitor.Tick(ref state.Tick);
            visitor.Random(state.Random);

            visitor.Array(nameof(SimState.StateOwner), state.StateOwner);
            visitor.Array(nameof(SimState.StateProvinceStart), state.StateProvinceStart);
            visitor.Array(nameof(SimState.StateProvinceCount), state.StateProvinceCount);
            visitor.Array(nameof(SimState.StatePopStart), state.StatePopStart);
            visitor.Array(nameof(SimState.StatePopCount), state.StatePopCount);

            visitor.Array(nameof(SimState.ProvinceState), state.ProvinceState);
            visitor.Array(nameof(SimState.ProvincePopStart), state.ProvincePopStart);
            visitor.Array(nameof(SimState.ProvincePopCount), state.ProvincePopCount);
            visitor.Array(nameof(SimState.ProvinceScratch), state.ProvinceScratch); // STOPGAP(SG-005): remove with the field.

            visitor.Array(nameof(SimState.PopProvince), state.PopProvince);
            visitor.Array(nameof(SimState.PopSize), state.PopSize);
            visitor.Array(nameof(SimState.PopType), state.PopType);
            visitor.Array(nameof(SimState.PopCulture), state.PopCulture);
            visitor.Array(nameof(SimState.PopLanguage), state.PopLanguage);
            visitor.Array(nameof(SimState.PopReligion), state.PopReligion);
            visitor.Array(nameof(SimState.PopAgeBand), state.PopAgeBand);
            visitor.Array(nameof(SimState.PopEducation), state.PopEducation);
            visitor.Array(nameof(SimState.PopWealth), state.PopWealth);
            visitor.Array(nameof(SimState.PopMilitancy), state.PopMilitancy);
            visitor.Array(nameof(SimState.PopConsciousness), state.PopConsciousness);
        }
    }
}
