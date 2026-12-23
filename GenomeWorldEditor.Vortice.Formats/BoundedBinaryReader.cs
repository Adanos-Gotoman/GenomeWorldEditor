using System;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats
{
    /// <summary>
    /// A little-endian reader constrained to one declared byte region.
    /// Child readers cannot read beyond their slice, even when the parent buffer has more data.
    /// </summary>
    public sealed class BoundedBinaryReader
    {
        private readonly ReadOnlyMemory<byte> _memory;
        private readonly long _baseOffset;
        private int _position;

        public int Length { get { return _memory.Length; } }
        public int Position { get { return _position; } }
        public int Remaining { get { return Length - _position; } }
        public long AbsoluteOffset { get { return _baseOffset + _position; } }
        public long RegionStart { get { return _baseOffset; } }
        public long RegionEnd { get { return _baseOffset + Length; } }

        public BoundedBinaryReader(byte[] data)
            : this(data == null ? throw new ArgumentNullException(nameof(data)) : new ReadOnlyMemory<byte>(data), 0)
        {
        }

        public BoundedBinaryReader(ReadOnlyMemory<byte> memory)
            : this(memory, 0)
        {
        }

        private BoundedBinaryReader(ReadOnlyMemory<byte> memory, long baseOffset)
        {
            _memory = memory;
            _baseOffset = baseOffset;
        }

        public void EnsureRemaining(int count, string context = null)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (count > Remaining)
                throw new BinaryParseException(
                    "unexpected-end",
                    string.Format("Need {0} byte(s), only {1} remain.", count, Remaining),
                    AbsoluteOffset,
                    context);
        }

        public void Seek(int position, string context = null)
        {
            if (position < 0 || position > Length)
                throw new BinaryParseException(
                    "seek-out-of-range",
                    string.Format("Position {0} is outside region [0, {1}].", position, Length),
                    AbsoluteOffset,
                    context);
            _position = position;
        }

        public void Skip(int count, string context = null)
        {
            EnsureRemaining(count, context);
            _position += count;
        }

        public byte ReadByte(string context = null)
        {
            EnsureRemaining(1, context);
            return _memory.Span[_position++];
        }

        public ushort ReadUInt16(string context = null)
        {
            EnsureRemaining(2, context);
            ReadOnlySpan<byte> span = _memory.Span;
            ushort value = (ushort)(span[_position] | (span[_position + 1] << 8));
            _position += 2;
            return value;
        }

        public short ReadInt16(string context = null)
        {
            return unchecked((short)ReadUInt16(context));
        }

        public uint ReadUInt32(string context = null)
        {
            EnsureRemaining(4, context);
            ReadOnlySpan<byte> span = _memory.Span;
            uint value = (uint)span[_position]
                | ((uint)span[_position + 1] << 8)
                | ((uint)span[_position + 2] << 16)
                | ((uint)span[_position + 3] << 24);
            _position += 4;
            return value;
        }

        public int ReadInt32(string context = null)
        {
            return unchecked((int)ReadUInt32(context));
        }

        public ulong ReadUInt64(string context = null)
        {
            EnsureRemaining(8, context);
            ReadOnlySpan<byte> span = _memory.Span;
            ulong value = (ulong)span[_position]
                | ((ulong)span[_position + 1] << 8)
                | ((ulong)span[_position + 2] << 16)
                | ((ulong)span[_position + 3] << 24)
                | ((ulong)span[_position + 4] << 32)
                | ((ulong)span[_position + 5] << 40)
                | ((ulong)span[_position + 6] << 48)
                | ((ulong)span[_position + 7] << 56);
            _position += 8;
            return value;
        }

        public long ReadInt64(string context = null)
        {
            return unchecked((long)ReadUInt64(context));
        }

        public float ReadSingle(string context = null)
        {
            EnsureRemaining(4, context);
            int bits = ReadInt32(context);
            return BitConverter.Int32BitsToSingle(bits);
        }

        public double ReadDouble(string context = null)
        {
            EnsureRemaining(8, context);
            long bits = ReadInt64(context);
            return BitConverter.Int64BitsToDouble(bits);
        }

        public byte[] ReadBytes(int count, string context = null)
        {
            EnsureRemaining(count, context);
            byte[] result = _memory.Slice(_position, count).ToArray();
            _position += count;
            return result;
        }

        public string ReadString(int byteCount, Encoding encoding, string context = null)
        {
            if (encoding == null) throw new ArgumentNullException(nameof(encoding));
            EnsureRemaining(byteCount, context);
            string value = encoding.GetString(_memory.Span.Slice(_position, byteCount));
            _position += byteCount;
            return value;
        }

        public bool TryReadMagic(ReadOnlySpan<byte> magic)
        {
            if (magic.Length > Remaining) return false;
            if (!_memory.Span.Slice(_position, magic.Length).SequenceEqual(magic))
                return false;
            _position += magic.Length;
            return true;
        }

        /// <summary>
        /// Creates a child reader for exactly count bytes and advances this reader.
        /// The child keeps absolute offsets for diagnostics.
        /// </summary>
        public BoundedBinaryReader ReadSlice(int count, string context = null)
        {
            EnsureRemaining(count, context);
            BoundedBinaryReader child = new BoundedBinaryReader(
                _memory.Slice(_position, count),
                AbsoluteOffset);
            _position += count;
            return child;
        }

        public OpaqueRange SkipOpaque(int count, string reason, string context = null)
        {
            long start = AbsoluteOffset;
            Skip(count, context);
            return new OpaqueRange(start, count, reason);
        }

        public byte[] CopyRegion()
        {
            return _memory.ToArray();
        }
    }

    public sealed class BinaryParseException : InvalidDataException
    {
        public string Code { get; }
        public long Offset { get; }
        public string Context { get; }

        public BinaryParseException(string code, string message, long offset, string context = null)
            : base(message)
        {
            Code = code ?? "binary-parse-error";
            Offset = offset;
            Context = context ?? string.Empty;
        }

        public ParseDiagnostic ToDiagnostic()
        {
            return new ParseDiagnostic(
                ParseDiagnosticSeverity.Error, Code, Message, Offset, Context);
        }
    }
}
