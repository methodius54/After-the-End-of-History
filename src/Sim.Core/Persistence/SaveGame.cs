using System;
using Sim.Core.Data;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Sim.Core.Persistence
{
    /// <summary>
    /// Writes and reads the complete <see cref="SimState"/>. A save plus the command log from the
    /// save's tick onward reproduces a game exactly.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Format</b> (all little-endian): the magic bytes "AEHS", the format version as two
    /// uint16 (major, minor), the <see cref="StaticDataHash"/> of the game data as uint64 (a save
    /// loads only with the same data), the seven entity counts as int32 (so the reader can allocate the
    /// state), then every field in <see cref="SimStateFields.Visit"/> order: counts and the tick
    /// as int32, the RNG as 4 uint64, and each array as an int32 length followed by its raw
    /// element bytes.
    /// </para>
    /// <para>
    /// <b>Versions:</b> bump <see cref="MinorVersion"/> for a change older saves can still load
    /// with a default filled in (the reader then needs a branch for older minors); bump
    /// <see cref="MajorVersion"/> and reset the minor to 0 for anything else. See "Save
    /// compatibility" in CLAUDE.md.
    /// </para>
    /// <para>
    /// Every problem with the file (wrong type, other major version, truncated, inconsistent
    /// contents) throws <see cref="InvalidDataException"/> with a readable message.
    /// </para>
    /// </remarks>
    public static class SaveGame
    {
        public const ushort MajorVersion = 11;
        public const ushort MinorVersion = 0;

        /// <summary>Largest entity count a save may declare: guards against a corrupt file asking for gigabytes.</summary>
        public const int MaxEntityCount = 10_000_000;

        private static ReadOnlySpan<byte> Magic => new[] { (byte)'A', (byte)'E', (byte)'H', (byte)'S' };

        // ---- Files (gzip-compressed) ----

        public static void WriteFile(SimState state, string path)
        {
            using var file = File.Create(path);
            using var gzip = new GZipStream(file, CompressionLevel.Optimal);
            Write(state, gzip);
        }

        public static SimState ReadFile(StaticData data, string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return Read(data, gzip);
        }

        // ---- Streams (uncompressed; wrap in GZipStream if wanted) ----

        public static void Write(SimState state, Stream stream)
        {
            RequireLittleEndian();
            stream.Write(Magic);
            BinaryIO.WriteUInt16(stream, MajorVersion);
            BinaryIO.WriteUInt16(stream, MinorVersion);
            BinaryIO.WriteUInt64(stream, StaticDataHash.Compute(state.Data));
            var counts = state.Counts;
            BinaryIO.WriteInt32(stream, counts.Nations);
            BinaryIO.WriteInt32(stream, counts.Regions);
            BinaryIO.WriteInt32(stream, counts.States);
            BinaryIO.WriteInt32(stream, counts.Provinces);
            BinaryIO.WriteInt32(stream, counts.Pops);
            BinaryIO.WriteInt32(stream, counts.Slots);
            BinaryIO.WriteInt32(stream, counts.Corporations);

            var visitor = new WriteVisitor(stream);
            SimStateFields.Visit(state, ref visitor);
        }

        /// <param name="data">The game data. Must be the data the save was made with.</param>
        public static SimState Read(StaticData data, Stream stream)
        {
            RequireLittleEndian();
            BinaryIO.ExpectMagic(stream, Magic, "save");
            ushort major = BinaryIO.ReadUInt16(stream);
            ushort minor = BinaryIO.ReadUInt16(stream);
            BinaryIO.CheckVersion(major, minor, MajorVersion, MinorVersion, "save");

            ulong dataHash = BinaryIO.ReadUInt64(stream);
            ulong expected = StaticDataHash.Compute(data);
            if (dataHash != expected)
                throw new InvalidDataException(
                    $"The save was made with different game data (data hash 0x{dataHash:X16}, these files give 0x{expected:X16}).");

            var counts = new SimStateCounts(
                nations: ReadCount(stream, "nation"),
                regions: ReadCount(stream, "region"),
                states: ReadCount(stream, "state"),
                provinces: ReadCount(stream, "province"),
                pops: ReadCount(stream, "pop"),
                slots: ReadCount(stream, "slot"),
                corporations: ReadCount(stream, "corporation"));

            // The RNG gets a placeholder seed here; the visitor restores the saved state into it.
            var state = new SimState(data, counts, SimRandom.FromSeed(0));
            var visitor = new ReadVisitor(stream);
            SimStateFields.Visit(state, ref visitor);

            string? problem = SimStateLayout.FindProblem(state);
            if (problem != null)
                throw new InvalidDataException("The save's contents are inconsistent: " + problem);
            return state;
        }

        private static int ReadCount(Stream stream, string what)
        {
            int count = BinaryIO.ReadInt32(stream);
            if (count <= 0 || count > MaxEntityCount)
                throw new InvalidDataException($"The save declares {count} {what}s, outside 1 to {MaxEntityCount}.");
            return count;
        }

        private static void RequireLittleEndian()
        {
            if (!BitConverter.IsLittleEndian)
                throw new PlatformNotSupportedException("Saves assume a little-endian CPU.");
        }

        private readonly struct WriteVisitor : IStateFieldVisitor
        {
            private readonly Stream _stream;

            public WriteVisitor(Stream stream) => _stream = stream;

            public void Count(string name, int value) => BinaryIO.WriteInt32(_stream, value);

            public void Tick(ref int tick) => BinaryIO.WriteInt32(_stream, tick);

            public void Random(SimRandom random)
            {
                Span<ulong> words = stackalloc ulong[SimRandom.StateLength];
                random.CopyStateTo(words);
                for (int i = 0; i < words.Length; i++)
                    BinaryIO.WriteUInt64(_stream, words[i]);
            }

            public void Array<T>(string name, T[] array) where T : unmanaged
            {
                BinaryIO.WriteInt32(_stream, array.Length);
                _stream.Write(MemoryMarshal.AsBytes(array.AsSpan()));
            }
        }

        private readonly struct ReadVisitor : IStateFieldVisitor
        {
            private readonly Stream _stream;

            public ReadVisitor(Stream stream) => _stream = stream;

            public void Count(string name, int value)
            {
                int saved = BinaryIO.ReadInt32(_stream);
                if (saved != value)
                    throw new InvalidDataException($"{name} is {saved} in the body but {value} in the header.");
            }

            public void Tick(ref int tick)
            {
                tick = BinaryIO.ReadInt32(_stream);
                if (tick < 0)
                    throw new InvalidDataException($"The save's tick is negative ({tick}).");
            }

            public void Random(SimRandom random)
            {
                Span<ulong> words = stackalloc ulong[SimRandom.StateLength];
                for (int i = 0; i < words.Length; i++)
                    words[i] = BinaryIO.ReadUInt64(_stream);
                try
                {
                    random.RestoreState(words);
                }
                catch (ArgumentException e)
                {
                    throw new InvalidDataException("The save's random generator state is invalid: " + e.Message);
                }
            }

            public void Array<T>(string name, T[] array) where T : unmanaged
            {
                int length = BinaryIO.ReadInt32(_stream);
                if (length != array.Length)
                    throw new InvalidDataException($"{name} has {length} elements in the save, but the counts say {array.Length}.");
                BinaryIO.ReadExactly(_stream, MemoryMarshal.AsBytes(array.AsSpan()));
            }
        }
    }
}
