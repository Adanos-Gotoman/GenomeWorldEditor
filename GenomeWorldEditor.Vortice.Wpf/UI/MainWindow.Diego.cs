using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private sealed record DiegoTarget(string Sector, string Layer, string Path)
    {
        public override string ToString() => Sector + "  /  " + Layer;
    }

    private void CreateDiego_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world" || string.IsNullOrWhiteSpace(_projectDir) ||
            string.IsNullOrWhiteSpace(_openWorldDir) || !Directory.Exists(_openWorldDir))
        {
            MessageBox.Show(this, "Open an original Gothic 3 project before creating Diego.", "Create Diego",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string dataRoot = _saveDataFolder;
        if (string.IsNullOrWhiteSpace(dataRoot) || !Directory.Exists(dataRoot))
        {
            MessageBox.Show(this, "Set the game's Data folder in Settings first. No files were changed.",
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        List<DiegoTarget> targets;
        try { targets = FindDiegoTargets(); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not read the project's registered sector layers: " + ex.Message,
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (targets.Count == 0)
        {
            MessageBox.Show(this,
                "No registered Dynamic (.lrentdat) layer was found in the enabled sectors of this world. No files were changed.",
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var picker = new Window
        {
            Title = "Create Diego — destination",
            Owner = this,
            Width = 480,
            Height = 190,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.ToolWindow
        };
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock
        {
            Text = "Choose the sector and registered Dynamic layer for the new Diego:",
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap
        });
        var list = new ComboBox { ItemsSource = targets, SelectedIndex = 0, MinHeight = 28 };
        panel.Children.Add(list);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var cancel = new Button { Content = "Cancel", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        var create = new Button { Content = "Create Diego", MinWidth = 110, IsDefault = true };
        buttons.Children.Add(cancel);
        buttons.Children.Add(create);
        panel.Children.Add(buttons);
        picker.Content = panel;
        create.Click += (_, _) => { if (list.SelectedItem != null) picker.DialogResult = true; };
        if (picker.ShowDialog() != true || list.SelectedItem is not DiegoTarget selected) return;

        string destination = selected.Path;
        string backup = destination + ".before-diego-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        try
        {
            // Keep a byte-for-byte rollback copy before touching the selected project layer.
            File.Copy(destination, backup, false);
            var catalog = new WorldFile.DiegoFactoryCatalog { DataRoot = dataRoot };
            // Spawn in front of the active camera, not on an arbitrary world X offset.
            var eye = _camera.GetEye();
            var target = _camera.Target;
            var forward = target - eye;
            if (forward.LengthSquared() < 0.0001f)
                throw new InvalidOperationException("Camera direction is degenerate; cannot choose a safe spawn transform.");
            forward = System.Numerics.Vector3.Normalize(forward);
            var spawn = eye + forward * 25f;
            float[] matrix =
            {
                1,0,0,0,
                0,1,0,0,
                0,0,1,0,
                spawn.X,spawn.Y,spawn.Z,1
            };
            if (!WorldFile.TryCreateDiegoBundle(destination, catalog, matrix, out var result))
            {
                try { File.Delete(backup); } catch { }
                MessageBox.Show(this, result.Error, "Create Diego", MessageBoxButton.OK, MessageBoxImage.Error);
                Log("Create Diego failed: " + result.Error);
                return;
            }

            try { MeshViewport.CurrentScene?.InvalidateSourceIndex(); } catch { }
            Log("Create Diego: sector=" + selected.Sector + " layer=" + selected.Layer);
            Log("Create Diego: " + destination);
            Log("Create Diego: backup " + backup);
            Log("Create Diego: GUID " + Convert.ToHexString(result.DiegoGuid));
            MessageBox.Show(this,
                "Diego was created in " + selected.Sector + " / " + selected.Layer + ".\n\n" +
                "Backup: " + backup + "\n" +
                "Reopen the project to refresh the viewport.",
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Create Diego failed: " + ex.Message, "Create Diego",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Log("Create Diego exception: " + ex);
        }
    }

    private List<DiegoTarget> FindDiegoTargets()
    {
        if (string.IsNullOrWhiteSpace(_projectDir)) return new List<DiegoTarget>();
        string projectFile = Directory.GetFiles(_projectDir, "*.prj", SearchOption.TopDirectoryOnly).SingleOrDefault()
            ?? throw new InvalidDataException("Expected exactly one .prj file in the project directory.");
        var chain = ProjectChain.Open(projectFile);
        var found = new List<DiegoTarget>();
        foreach (var sector in chain.Sectors)
        {
            if (!sector.Enabled || string.IsNullOrWhiteSpace(sector.SecDatPath)) continue;
            foreach (string entry in sector.LrentdatFiles)
            {
                if (string.IsNullOrWhiteSpace(entry) ||
                    !entry.EndsWith(".lrentdat", StringComparison.OrdinalIgnoreCase)) continue;
                string normalized = entry.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                string worldRoot = Path.GetFullPath(chain.WorldDirectory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string direct = Path.GetFullPath(Path.Combine(worldRoot, normalized));
                string[] matches;
                if (direct.StartsWith(worldRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(direct))
                    matches = new[] { direct };
                else
                {
                    // A registered entry may be stored as a leaf name; resolve it only
                    // when exactly one file with that name exists inside the active world.
                    string leaf = Path.GetFileName(normalized);
                    matches = Directory.GetFiles(worldRoot, leaf, SearchOption.AllDirectories)
                        .Where(p => Path.GetFileName(p).Equals(leaf, StringComparison.OrdinalIgnoreCase))
                        .Select(Path.GetFullPath)
                        .Where(p => p.StartsWith(worldRoot, StringComparison.OrdinalIgnoreCase))
                        .ToArray();
                }
                if (matches.Length != 1) continue;
                string layer = Path.GetFileNameWithoutExtension(matches[0]);
                found.Add(new DiegoTarget(sector.Name, layer, matches[0]));
            }
        }
        return found.GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First()).OrderBy(x => x.Sector, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Layer, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
