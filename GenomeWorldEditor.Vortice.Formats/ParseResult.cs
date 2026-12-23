using System;
using System.Collections.Generic;

namespace GenomeWorldEditor.Dx11.Formats
{
    /// <summary>Outcome of parsing one bounded binary region.</summary>
    public enum ParseStatus
    {
        Success,
        Partial,
        Failure
    }

    public enum ParseDiagnosticSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class ParseDiagnostic
    {
        public ParseDiagnosticSeverity Severity { get; }
        public string Code { get; }
        public string Message { get; }
        public long Offset { get; }
        public string Context { get; }

        public ParseDiagnostic(
            ParseDiagnosticSeverity severity,
            string code,
            string message,
            long offset,
            string context = null)
        {
            Severity = severity;
            Code = code ?? "unspecified";
            Message = message ?? string.Empty;
            Offset = offset;
            Context = context ?? string.Empty;
        }

        public override string ToString()
        {
            return string.Format(
                "{0} {1} at 0x{2:X}: {3}{4}",
                Severity,
                Code,
                Offset,
                Message,
                string.IsNullOrEmpty(Context) ? string.Empty : " [" + Context + "]");
        }
    }

    /// <summary>
    /// A byte range intentionally not interpreted by the current parser.
    /// Offsets are absolute within the original input buffer.
    /// </summary>
    public sealed class OpaqueRange
    {
        public long Offset { get; }
        public int Length { get; }
        public string Reason { get; }

        public OpaqueRange(long offset, int length, string reason)
        {
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            Offset = offset;
            Length = length;
            Reason = reason ?? string.Empty;
        }
    }

    /// <summary>
    /// Non-breaking diagnostic envelope for existing format readers.
    /// It does not claim that a decoded value is semantically complete.
    /// </summary>
    public sealed class ParseResult<T>
    {
        private readonly List<ParseDiagnostic> _diagnostics;
        private readonly List<OpaqueRange> _opaqueRanges;

        public ParseStatus Status { get; }
        public T Value { get; }
        public bool HasValue { get; }
        public long ConsumedBytes { get; }
        public IReadOnlyList<ParseDiagnostic> Diagnostics { get { return _diagnostics; } }
        public IReadOnlyList<OpaqueRange> OpaqueRanges { get { return _opaqueRanges; } }

        private ParseResult(
            ParseStatus status,
            T value,
            bool hasValue,
            long consumedBytes,
            IEnumerable<ParseDiagnostic> diagnostics,
            IEnumerable<OpaqueRange> opaqueRanges)
        {
            if (consumedBytes < 0) throw new ArgumentOutOfRangeException(nameof(consumedBytes));
            Status = status;
            Value = value;
            HasValue = hasValue;
            ConsumedBytes = consumedBytes;
            _diagnostics = diagnostics == null
                ? new List<ParseDiagnostic>()
                : new List<ParseDiagnostic>(diagnostics);
            _opaqueRanges = opaqueRanges == null
                ? new List<OpaqueRange>()
                : new List<OpaqueRange>(opaqueRanges);
        }

        public static ParseResult<T> Success(
            T value,
            long consumedBytes,
            IEnumerable<ParseDiagnostic> diagnostics = null,
            IEnumerable<OpaqueRange> opaqueRanges = null)
        {
            return new ParseResult<T>(
                ParseStatus.Success, value, true, consumedBytes, diagnostics, opaqueRanges);
        }

        public static ParseResult<T> Partial(
            T value,
            long consumedBytes,
            IEnumerable<ParseDiagnostic> diagnostics,
            IEnumerable<OpaqueRange> opaqueRanges = null)
        {
            return new ParseResult<T>(
                ParseStatus.Partial, value, true, consumedBytes, diagnostics, opaqueRanges);
        }

        public static ParseResult<T> Failure(
            long consumedBytes,
            IEnumerable<ParseDiagnostic> diagnostics,
            IEnumerable<OpaqueRange> opaqueRanges = null)
        {
            return new ParseResult<T>(
                ParseStatus.Failure, default(T), false, consumedBytes, diagnostics, opaqueRanges);
        }
    }
}
