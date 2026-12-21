using System.Text;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class SceneIds
{
    public static string Norm(string? guid)
    {
        if (string.IsNullOrEmpty(guid)) return "";
        var sb = new StringBuilder(32);
        for (int i = 0; i < guid.Length; i++)
        {
            char c = guid[i];
            if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
                sb.Append(char.ToUpperInvariant(c));
        }
        return sb.Length == 32 ? sb.ToString() : "";
    }
}
