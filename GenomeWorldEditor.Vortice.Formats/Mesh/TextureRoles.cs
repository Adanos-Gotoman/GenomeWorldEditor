using System.IO;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Decides whether a Genome texture path is a color map, a normal, or a specular.</summary>
    public static class TextureRoles
    {
        public static bool IsNormal(string path)
        {
            string stem = Stem(path);
            if (stem.Length == 0) return false;
            return stem.Contains("normal") || stem.Contains("norm") || stem.Contains("nmap")
                || stem.Contains("nrm") || stem.Contains("_nm") || stem.Contains("ddn")
                || stem.Contains("bump") || stem.EndsWith("_n");
        }

        public static bool IsSpecular(string path)
        {
            string stem = Stem(path);
            if (stem.Length == 0) return false;
            return stem.Contains("spec") || stem.Contains("_sp") || stem.Contains("gloss");
        }

        public static bool IsColor(string path) => !string.IsNullOrWhiteSpace(path) && !IsNormal(path) && !IsSpecular(path);

        static string Stem(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string leaf = Path.GetFileName(path.Replace('\\', '/')).ToLowerInvariant();
            int dot = leaf.IndexOf('.');
            return dot > 0 ? leaf.Substring(0, dot) : leaf;
        }
    }
}
