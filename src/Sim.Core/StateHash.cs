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
    /// <b>What goes in:</b> every field listed in <see cref="SimStateFields.Visit"/>, in that
    /// order: counts and the tick as 4 bytes each, the RNG state, and each array as its length
    /// then its raw bytes. Mixing in lengths means data shifting from one array into the next
    /// still changes the hash.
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

            var visitor = new HashVisitor { Hash = OffsetBasis };
            SimStateFields.Visit(state, ref visitor);
            return visitor.Hash;
        }

        /// <summary>Folds each visited field into the running hash.</summary>
        private struct HashVisitor : IStateFieldVisitor
        {
            public ulong Hash;

            public void Count(string name, int value) => Hash = AddInt(Hash, value);

            public void Tick(ref int tick) => Hash = AddInt(Hash, tick);

            public void Random(SimRandom random)
            {
                // stackalloc puts the buffer on the stack instead of the heap: no garbage.
                Span<ulong> words = stackalloc ulong[SimRandom.StateLength];
                random.CopyStateTo(words);
                Hash = AddBytes(Hash, MemoryMarshal.AsBytes(words));
            }

            public void Array<T>(string name, T[] array) where T : unmanaged
            {
                Hash = AddInt(Hash, array.Length);
                Hash = AddBytes(Hash, MemoryMarshal.AsBytes(array.AsSpan()));
            }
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
