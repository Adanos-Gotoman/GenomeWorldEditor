using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// Gothic 3 / Genome stores positions Z-up (X east, Y north, Z up).
    /// The renderer is Y-up. The conversion is an axis swap, not a mirror:
    /// (x, y, z) -> (x, z, y). Negating X reflects the continent across the origin
    /// and drops Myrtana geometry (Silden) onto the opposite region (Varant).
    /// </summary>
    public static class GenomeCoords
    {
        public static void SwapYz(float[] a, int i)
        {
            float y = a[i + 1];
            a[i + 1] = a[i + 2];
            a[i + 2] = y;
        }

        public static Vector3 FileToRender(float x, float y, float z) => new Vector3(x, z, y);

        public static void SwapYzBounds(float[] min, float[] max)
        {
            float minY = min[1], maxY = max[1], minZ = min[2], maxZ = max[2];
            min[1] = minZ;
            max[1] = maxZ;
            min[2] = minY;
            max[2] = maxY;
            for (int i = 0; i < 3; i++)
            {
                if (min[i] > max[i])
                {
                    float t = min[i];
                    min[i] = max[i];
                    max[i] = t;
                }
            }
        }

        /// <summary>Row-major 4x4, translation in elements 12..14. Same swaps as a Y/Z axis exchange.</summary>
        public static void ShiftMatrix(float[] a)
        {
            if (a == null || a.Length < 16) return;
            Swap(a, 1, 2);
            Swap(a, 4, 8);
            Swap(a, 5, 10);
            Swap(a, 6, 9);
            Swap(a, 7, 11);
            Swap(a, 13, 14);
        }

        public static void ShiftMatrix(ref Matrix4x4 m)
        {
            Swap(ref m.M12, ref m.M13);
            Swap(ref m.M21, ref m.M31);
            Swap(ref m.M22, ref m.M33);
            Swap(ref m.M23, ref m.M32);
            Swap(ref m.M24, ref m.M34);
            Swap(ref m.M42, ref m.M43);
        }

        static void Swap(float[] a, int i, int j) { float t = a[i]; a[i] = a[j]; a[j] = t; }
        static void Swap(ref float a, ref float b) { float t = a; a = b; b = t; }
    }
}
