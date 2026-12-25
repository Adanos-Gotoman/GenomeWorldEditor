using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private void CreateDiego_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world" || string.IsNullOrWhiteSpace(_projectDir) ||
            string.IsNullOrWhiteSpace(_openWorldDir) || !Directory.Exists(_openWorldDir))
        {
            MessageBox.Show(this, "Open an original Gothic 3 project before creating Diego.", "Create Diego",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // The factory writes only an existing Dynamic layer. Never guess a layer
        // registration or create .lrent/.secdat metadata from the UI.
        string[] candidates;
        try
        {
            candidates = Directory.GetFiles(_openWorldDir, "*.lrentdat", SearchOption.AllDirectories)
                .Where(p => Path.GetFileName(Path.GetDirectoryName(p) ?? "")
                    .StartsWith("SysDyn", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not locate the project's Dynamic layer: " + ex.Message,
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (candidates.Length != 1)
        {
            MessageBox.Show(this,
                candidates.Length == 0
                    ? "This project has no existing SysDyn Dynamic layer. No files were changed."
                    : "The project has more than one SysDyn layer. Automatic target selection is not safe yet; no files were changed.",
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string dataRoot = _saveDataFolder;
        if (string.IsNullOrWhiteSpace(dataRoot) || !Directory.Exists(dataRoot))
        {
            MessageBox.Show(this, "Set the game's Data folder in Settings first. No files were changed.",
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(this,
            "Create a new Diego (NPC + Stand FreePoint + Head + Body) in the currently open project's existing Dynamic layer?\n\n" +
            "The original game Data folder is read-only for this operation. The selected project layer will be backed up before writing.",
            "Create Diego", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        string destination = candidates[0];
        string backup = destination + ".before-diego-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        try
        {
            File.Copy(destination, backup, false);
            var catalog = new WorldFile.DiegoFactoryCatalog { DataRoot = dataRoot };
            var target = _camera.Target;
            float[] matrix =
            {
                1,0,0,0,
                0,1,0,0,
                0,0,1,0,
                target.X,target.Y,target.Z,1
            };
            // Put the first test instance near the current camera target.
            matrix[12] += 25f;
            if (!WorldFile.TryCreateDiegoBundle(destination, catalog, matrix, out var result))
            {
                try { File.Delete(backup); } catch { }
                MessageBox.Show(this, result.Error, "Create Diego", MessageBoxButton.OK, MessageBoxImage.Error);
                Log("Create Diego failed: " + result.Error);
                return;
            }

            try { _projectContext?.Invalidate(destination); } catch { }
            try { MeshViewport.CurrentScene?.InvalidateSourceIndex(); } catch { }
            Log("Create Diego: " + destination);
            Log("Create Diego: backup " + backup);
            Log("Create Diego: GUID " + Convert.ToHexString(result.DiegoGuid));
            MessageBox.Show(this,
                "Diego was created in the project's Dynamic layer.\n\n" +
                "Backup: " + backup + "\n" +
                "Save/reopen the project to refresh the viewport.",
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Create Diego failed: " + ex.Message, "Create Diego",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Log("Create Diego exception: " + ex);
        }
    }
}
