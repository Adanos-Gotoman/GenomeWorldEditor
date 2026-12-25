using System;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// FXA chunk walker helpers. Section 16 is the FileInfo block: 8 prefix bytes
    /// plus three int32-prefixed strings. Two Diego head files store a short size
    /// in that header; the next chunk starts after the consumed strings.
    /// </summary>
    internal static class FxaSectionWalk
    {
        public const uint FileInfoSectionId = 16;

        public static bool TryMeasurePayloadEnd(byte[] data, int sectionStart, uint sectionId, uint declaredRawSize, out int payloadEnd)
        {
            payloadEnd = sectionStart + 12 + (int)declaredRawSize;
            if (data == null || sectionId != FileInfoSectionId) return false;
            if (!TryReadFileInfoEnd(data, sectionStart, out int measuredEnd)) return false;
            if (measuredEnd < sectionStart + 12 || measuredEnd > data.Length) return false;
            payloadEnd = measuredEnd;
            return true;
        }

        public static bool TryReadFileInfoEnd(byte[] data, int sectionStart, out int end)
        {
            end = -1;
            if (data == null || sectionStart < 0 || sectionStart + 20 > data.Length) return false;
            int pos = sectionStart + 12 + 8;
            for (int i = 0; i < 3; i++)
            {
                if (pos + 4 > data.Length) return false;
                int len = BitConverter.ToInt32(data, pos);
                pos += 4;
                if (len < 0 || len > 4096 || pos + len > data.Length) return false;
                pos += len;
            }
            end = pos;
            return true;
        }
    }
}
