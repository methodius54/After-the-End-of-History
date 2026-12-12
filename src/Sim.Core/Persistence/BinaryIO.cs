using System;
using System.Buffers.Binary;
using System.IO;

namespace Sim.Core.Persistence
{
    /// <summary>
    /// Little-endian reads and writes of primitive values, shared by the save and command log
    /// formats. Every multi-byte value in those files is little-endian, whatever the CPU.
    /// </summary>
    internal static class BinaryIO
    {
        public static void WriteUInt16(Stream stream, ushort value)
        {
            Span<byte> buffer = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(buffer, value);
            stream.Write(buffer);
        }

        public static void WriteInt32(Stream stream, int value)
        {
            Span<byte> buffer = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
            stream.Write(buffer);
        }

        public static void WriteInt64(Stream stream, long value)
        {
            Span<byte> buffer = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
            stream.Write(buffer);
        }

        public static void WriteUInt64(Stream stream, ulong value)
        {
            Span<byte> buffer = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(buffer, value);
            stream.Write(buffer);
        }

        public static byte ReadByte(Stream stream)
        {
            int value = stream.ReadByte();
            if (value < 0)
                throw Truncated();
            return (byte)value;
        }

        public static ushort ReadUInt16(Stream stream)
        {
            Span<byte> buffer = stackalloc byte[2];
            ReadExactly(stream, buffer);
            return BinaryPrimitives.ReadUInt16LittleEndian(buffer);
        }

        public static int ReadInt32(Stream stream)
        {
            Span<byte> buffer = stackalloc byte[4];
            ReadExactly(stream, buffer);
            return BinaryPrimitives.ReadInt32LittleEndian(buffer);
        }

        public static long ReadInt64(Stream stream)
        {
            Span<byte> buffer = stackalloc byte[8];
            ReadExactly(stream, buffer);
            return BinaryPrimitives.ReadInt64LittleEndian(buffer);
        }

        public static ulong ReadUInt64(Stream stream)
        {
            Span<byte> buffer = stackalloc byte[8];
            ReadExactly(stream, buffer);
            return BinaryPrimitives.ReadUInt64LittleEndian(buffer);
        }

        /// <summary>
        /// Fills the whole buffer. Stream.Read may return fewer bytes than asked (a compressed or
        /// network stream often does), so it loops; running out of data means a truncated file.
        /// </summary>
        public static void ReadExactly(Stream stream, Span<byte> buffer)
        {
            while (buffer.Length > 0)
            {
                int read = stream.Read(buffer);
                if (read == 0)
                    throw Truncated();
                buffer = buffer.Slice(read);
            }
        }

        /// <summary>Checks a 4-byte file signature, so a wrong file fails with a clear message.</summary>
        public static void ExpectMagic(Stream stream, ReadOnlySpan<byte> magic, string what)
        {
            Span<byte> found = stackalloc byte[4];
            ReadExactly(stream, found);
            if (!found.SequenceEqual(magic))
                throw new InvalidDataException($"Not a {what} file.");
        }

        public static InvalidDataException Truncated() => new InvalidDataException("The file ends early: it is truncated or corrupt.");

        /// <summary>
        /// Rejects files from another major version, or a newer minor version than this build
        /// knows. Older minor versions of the same major load (CLAUDE.md, save compatibility).
        /// </summary>
        public static void CheckVersion(ushort major, ushort minor, ushort currentMajor, ushort currentMinor, string what)
        {
            if (major != currentMajor)
                throw new InvalidDataException(
                    $"This {what} is format version {major}.{minor}, but this build reads major version {currentMajor}. " +
                    "Files from a different major version can't be loaded.");
            if (minor > currentMinor)
                throw new InvalidDataException(
                    $"This {what} is format version {major}.{minor}, newer than this build ({currentMajor}.{currentMinor}). Update the game to load it.");
        }
    }
}
