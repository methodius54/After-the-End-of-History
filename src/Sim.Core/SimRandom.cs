using System;

namespace Sim.Core
{
    /// <summary>
    /// The sim's one random number generator: xoshiro256** by Blackman and Vigna
    /// (https://prng.di.unimi.it/), seeded through SplitMix64 as the authors recommend.
    /// Same seed and same sequence of calls give the same numbers on every machine.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why a class, not a struct (Java contrast):</b> in Java every object is a reference,
    /// so passing a <c>Random</c> around always shares one generator. In C# a <c>struct</c>
    /// is copied on assignment and when passed by value. A struct RNG copied by accident
    /// would produce the same numbers as the original from that point on, a silent fork that
    /// breaks determinism. As a <c>class</c> there is only ever one shared instance, as in Java.
    /// </para>
    /// <para>
    /// <b>Rules:</b> create one per simulation, owned by the sim state, and draw from it in a
    /// fixed order. Its 256-bit state is read with <see cref="CopyStateTo"/> and restored with
    /// <see cref="FromState"/>, so saves and state hashes include it.
    /// </para>
    /// </remarks>
    public sealed class SimRandom
    {
        /// <summary>Number of <see cref="ulong"/> words in the state.</summary>
        public const int StateLength = 4;

        private ulong _s0, _s1, _s2, _s3;

        private SimRandom(ulong s0, ulong s1, ulong s2, ulong s3)
        {
            _s0 = s0;
            _s1 = s1;
            _s2 = s2;
            _s3 = s3;
        }

        /// <summary>
        /// A generator from a 64-bit seed. The seed fills the state through SplitMix64,
        /// whose consecutive outputs are never all zero, so any seed is valid.
        /// </summary>
        public static SimRandom FromSeed(ulong seed)
        {
            ulong x = seed;
            ulong s0 = SplitMix64(ref x);
            ulong s1 = SplitMix64(ref x);
            ulong s2 = SplitMix64(ref x);
            ulong s3 = SplitMix64(ref x);
            return new SimRandom(s0, s1, s2, s3);
        }

        /// <summary>A generator restored from a saved state (see <see cref="CopyStateTo"/>).</summary>
        public static SimRandom FromState(ReadOnlySpan<ulong> state)
        {
            CheckState(state);
            return new SimRandom(state[0], state[1], state[2], state[3]);
        }

        /// <summary>
        /// Overwrites this generator's state in place, e.g. when loading a save into a state
        /// that already owns this instance.
        /// </summary>
        public void RestoreState(ReadOnlySpan<ulong> state)
        {
            CheckState(state);
            _s0 = state[0];
            _s1 = state[1];
            _s2 = state[2];
            _s3 = state[3];
        }

        private static void CheckState(ReadOnlySpan<ulong> state)
        {
            if (state.Length != StateLength)
                throw new ArgumentException($"State must have {StateLength} words.", nameof(state));
            if ((state[0] | state[1] | state[2] | state[3]) == 0)
                throw new ArgumentException("State must not be all zeros: the generator would only produce zeros.", nameof(state));
        }

        /// <summary>
        /// Writes the 4-word state into <paramref name="destination"/>, for saving and hashing.
        /// </summary>
        /// <remarks>
        /// <b>Span&lt;T&gt;</b> is a view over existing memory (an array, part of an array, or
        /// the stack), not a new array, so this allocates nothing. Java has no equivalent;
        /// the closest is passing an array plus an offset.
        /// </remarks>
        public void CopyStateTo(Span<ulong> destination)
        {
            if (destination.Length < StateLength)
                throw new ArgumentException($"Destination needs {StateLength} words.", nameof(destination));
            destination[0] = _s0;
            destination[1] = _s1;
            destination[2] = _s2;
            destination[3] = _s3;
        }

        /// <summary>The next 64 random bits. This is xoshiro256** next(), unchanged.</summary>
        public ulong NextUInt64()
        {
            ulong result = RotateLeft(_s1 * 5, 7) * 9;
            ulong t = _s1 << 17;

            _s2 ^= _s0;
            _s3 ^= _s1;
            _s1 ^= _s2;
            _s0 ^= _s3;

            _s2 ^= t;
            _s3 = RotateLeft(_s3, 45);

            return result;
        }

        /// <summary>
        /// A uniform value in [0, <paramref name="bound"/>), with no bias. Uses Lemire's
        /// multiply-and-reject method (https://arxiv.org/abs/1805.10941): usually exactly one
        /// draw, occasionally more, and never floating point or a biased <c>%</c>.
        /// </summary>
        public ulong NextBelow(ulong bound)
        {
            if (bound == 0)
                throw new ArgumentOutOfRangeException(nameof(bound), "Bound must be positive.");

            // The high half of random × bound is the answer. Results whose low half falls in the
            // small "leftover" zone would be over-represented, so those draws are rejected.
            UInt128Math.Multiply64x64(NextUInt64(), bound, out ulong high, out ulong low);
            if (low < bound)
            {
                ulong threshold = RejectionThreshold(bound);
                while (low < threshold)
                    UInt128Math.Multiply64x64(NextUInt64(), bound, out high, out low);
            }
            return high;
        }

        /// <summary>A uniform int in [0, <paramref name="maxExclusive"/>). E.g. picking an array index.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Must be positive.");
            return (int)NextBelow((ulong)maxExclusive);
        }

        /// <summary>
        /// True with the given probability, at the precision of <see cref="Fixed"/> (0.0001).
        /// Probabilities ≤ 0 are never true; ≥ 1 are always true.
        /// </summary>
        /// <remarks>
        /// Always consumes exactly one draw, even for 0 or 1, so the position in the random
        /// stream doesn't depend on the probability. That keeps the sequence of draws for later
        /// code the same when a balance number changes. That matters for debugging; for
        /// determinism, only the order of calls matters.
        /// </remarks>
        public bool Chance(Fixed probability)
        {
            ulong roll = NextBelow((ulong)Fixed.Scale); // 0 .. 9999
            return (long)roll < probability.Raw;
        }

        /// <summary>
        /// 2^64 mod <paramref name="bound"/>: the size of the biased zone that NextBelow rejects.
        /// Computed as (2^64 − bound) mod bound, which fits in 64 bits.
        /// </summary>
        internal static ulong RejectionThreshold(ulong bound) => unchecked(0 - bound) % bound;

        private static ulong RotateLeft(ulong x, int k) => (x << k) | (x >> (64 - k));

        /// <summary>SplitMix64 next(), unchanged from the reference. Only used for seeding.</summary>
        private static ulong SplitMix64(ref ulong x)
        {
            ulong z = x += 0x9E3779B97F4A7C15;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }
}
