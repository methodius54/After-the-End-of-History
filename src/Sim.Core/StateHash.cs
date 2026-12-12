using System;
using System.Runtime.InteropServices;

namespace Sim.Core
{
    /// <summary>
    /// A 64-bit fingerprint of the entire <see cref="SimState"/>. Two machines whose hashes match
    /// almost certainly have identical states; lockstep multiplayer compares these to detect
    /// desyncs, and the determinism test compares them between runs.
    /// </summary>
    /// <remarks>
    /// <para>
    /// FNV-1a, 64-bit (constants from the reference implementation, https://github.com/lcn2/fnv).
    /// Never use <c>GetHashCode</c> or <c>System.HashCode</c> for this: .NET randomises them per
    /// process, so they differ between runs.
    /// </para>
    /// <para>
    /// <b>What goes in:</b> every entity count, the tick, the RNG state, and every array (its
    /// length, then its raw bytes). Mixing in lengths means data shifting from one array into
    /// the next still changes the hash. A test fails if a new <see cref="SimState"/> field is
    /// not covered, so add new fields here.
    /// </para>
    /// <para>
    /// <b>Byte order:</b> arrays are hashed as their raw in-memory bytes, which depend on the
    /// CPU's byte order. Every realistic target (x64, ARM64) is little-endian, so the hash
    /// refuses to run on anything else rather than slowing every machine down.
    /// </para>
    /// <para>Allocates nothing.</para>
    /// </remarks>
    public static class StateHash
    {
        public const ulong OffsetBasis = 0xCBF29CE484222325;
        public const ulong Prime = 0x100000001B3;

        public static ulong Compute(SimState state)
        {
            if (!BitConverter.IsLittleEndian)
                throw new PlatformNotSupportedException("StateHash assumes a little-endian CPU.");

            ulong hash = OffsetBasis;

            hash = AddInt(hash, state.NationCount);
            hash = AddInt(hash, state.StateCount);
            hash = AddInt(hash, state.ProvinceCount);
            hash = AddInt(hash, state.PopCount);
            hash = AddInt(hash, state.Tick);

            // stackalloc puts the buffer on the stack instead of the heap: no garbage.
            Span<ulong> rng = stackalloc ulong[SimRandom.StateLength];
            state.Random.CopyStateTo(rng);
            hash = AddBytes(hash, MemoryMarshal.AsBytes(rng));

            hash = AddArray(hash, state.StateOwner);
            hash = AddArray(hash, state.StateProvinceStart);
            hash = AddArray(hash, state.StateProvinceCount);
            hash = AddArray(hash, state.StatePopStart);
            hash = AddArray(hash, state.StatePopCount);

            hash = AddArray(hash, state.ProvinceState);
            hash = AddArray(hash, state.ProvincePopStart);
            hash = AddArray(hash, state.ProvincePopCount);
            hash = AddArray(hash, state.ProvinceScratch); // STOPGAP(SG-005): remove with the field.

            hash = AddArray(hash, state.PopProvince);
            hash = AddArray(hash, state.PopSize);
            hash = AddArray(hash, state.PopType);
            hash = AddArray(hash, state.PopCulture);
            hash = AddArray(hash, state.PopLanguage);
            hash = AddArray(hash, state.PopReligion);
            hash = AddArray(hash, state.PopAgeBand);
            hash = AddArray(hash, state.PopEducation);
            hash = AddArray(hash, state.PopWealth);
            hash = AddArray(hash, state.PopMilitancy);
            hash = AddArray(hash, state.PopConsciousness);

            return hash;
        }

        /// <summary>
        /// Hashes an array's length, then its contents viewed as raw bytes.
        /// </summary>
        /// <remarks>
        /// <c>where T : struct</c> limits T to value types, so the array holds the values
        /// themselves and <c>MemoryMarshal.AsBytes</c> can view it as bytes without copying.
        /// (Java generics can't do this: they only work with objects.)
        /// </remarks>
        private static ulong AddArray<T>(ulong hash, T[] array) where T : struct
        {
            hash = AddInt(hash, array.Length);
            return AddBytes(hash, MemoryMarshal.AsBytes(array.AsSpan()));
        }

        /// <summary>The FNV-1a step over a run of bytes: XOR in each byte, then multiply by the prime.</summary>
        internal static ulong AddBytes(ulong hash, ReadOnlySpan<byte> bytes)
        {
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= Prime;
            }
            return hash;
        }

        /// <summary>Hashes the 4 bytes of an int, lowest byte first.</summary>
        private static ulong AddInt(ulong hash, int value)
        {
            for (int shift = 0; shift < 32; shift += 8)
            {
                hash ^= (byte)(value >> shift);
                hash *= Prime;
            }
            return hash;
        }
    }
}
