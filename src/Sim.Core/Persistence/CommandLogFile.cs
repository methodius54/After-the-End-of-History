using System;
using System.IO;
using System.IO.Compression;
using Sim.Core.Commands;

namespace Sim.Core.Persistence
{
    /// <summary>
    /// Writes and reads a <see cref="CommandLog"/>. Together with a save, a log replays a game
    /// exactly: useful for bug reports, desync investigation and (later) rejoining.
    /// </summary>
    /// <remarks>
    /// <b>Format</b> (all little-endian): the magic bytes "AEHL", the format version as two
    /// uint16 (major, minor), the command count as int32, then each command field by field
    /// (35 bytes): tick int32, player slot byte, sequence int32, type uint16, target0 int32,
    /// target1 int32, value0 int64, value1 int64. Fields are written one by one rather than as
    /// the struct's raw bytes, because the struct contains padding with unspecified contents.
    /// </remarks>
    public static class CommandLogFile
    {
        public const ushort MajorVersion = 1;
        public const ushort MinorVersion = 0;

        /// <summary>Largest command count a file may declare: guards against a corrupt file.</summary>
        public const int MaxCommandCount = 100_000_000;

        private static ReadOnlySpan<byte> Magic => new[] { (byte)'A', (byte)'E', (byte)'H', (byte)'L' };

        public static void WriteFile(CommandLog log, string path)
        {
            using var file = File.Create(path);
            using var gzip = new GZipStream(file, CompressionLevel.Optimal);
            Write(log, gzip);
        }

        public static CommandLog ReadFile(string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return Read(gzip);
        }

        public static void Write(CommandLog log, Stream stream)
        {
            stream.Write(Magic);
            BinaryIO.WriteUInt16(stream, MajorVersion);
            BinaryIO.WriteUInt16(stream, MinorVersion);

            var commands = log.All;
            BinaryIO.WriteInt32(stream, commands.Length);
            for (int i = 0; i < commands.Length; i++)
            {
                ref readonly Command c = ref commands[i];
                BinaryIO.WriteInt32(stream, c.Tick);
                stream.WriteByte(c.PlayerSlot);
                BinaryIO.WriteInt32(stream, c.Sequence);
                BinaryIO.WriteUInt16(stream, (ushort)c.Type);
                BinaryIO.WriteInt32(stream, c.Target0);
                BinaryIO.WriteInt32(stream, c.Target1);
                BinaryIO.WriteInt64(stream, c.Value0);
                BinaryIO.WriteInt64(stream, c.Value1);
            }
        }

        public static CommandLog Read(Stream stream)
        {
            BinaryIO.ExpectMagic(stream, Magic, "command log");
            ushort major = BinaryIO.ReadUInt16(stream);
            ushort minor = BinaryIO.ReadUInt16(stream);
            BinaryIO.CheckVersion(major, minor, MajorVersion, MinorVersion, "command log");

            int count = BinaryIO.ReadInt32(stream);
            if (count < 0 || count > MaxCommandCount)
                throw new InvalidDataException($"The command log declares {count} commands, outside 0 to {MaxCommandCount}.");

            // Start small and let the log grow as commands actually arrive: the count comes from an
            // unverified header, and trusting it up front would let a corrupt file allocate gigabytes.
            var log = new CommandLog(Math.Min(count, 65_536));
            for (int i = 0; i < count; i++)
            {
                int tick = BinaryIO.ReadInt32(stream);
                byte slot = BinaryIO.ReadByte(stream);
                int sequence = BinaryIO.ReadInt32(stream);
                var type = (CommandType)BinaryIO.ReadUInt16(stream);
                int target0 = BinaryIO.ReadInt32(stream);
                int target1 = BinaryIO.ReadInt32(stream);
                long value0 = BinaryIO.ReadInt64(stream);
                long value1 = BinaryIO.ReadInt64(stream);

                // Unknown types are kept: validation rejects them when they're applied, exactly as
                // it did in the original run, so the replay stays identical.
                try
                {
                    log.Add(new Command(tick, slot, sequence, type, target0, target1, value0, value1));
                }
                catch (ArgumentException)
                {
                    throw new InvalidDataException($"Command {i} in the log is out of (tick, slot, sequence) order.");
                }
            }
            return log;
        }
    }
}
