using System.IO;
using System.Windows;
using System.Windows.Controls;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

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

        string? dataRoot = ResolveDiegoDataRoot();
        if (dataRoot == null)
        {
            MessageBox.Show(this,
                "The configured game Data folder does not contain the measured Diego templates and seed files. " +
                "Add the correct loose Data root to the editor's indexed Data folders. No files were changed.",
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
            // Render coordinates are X=east, Y=north, Z=up.
            // Genome file matrices store X=east, Y=up, Z=north.
            float[] matrix =
            {
                1,0,0,0,
                0,1,0,0,
                0,0,1,0,
                spawn.X,spawn.Z,spawn.Y,1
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
            RefreshSectorPayload(destination);
            ReloadOpenProjectAfterSectorWrite(destination);
            MessageBox.Show(this,
                "Diego was created in " + selected.Sector + " / " + selected.Layer + ".\n\n" +
                "Backup: " + backup,
                "Create Diego", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Create Diego failed: " + ex.Message, "Create Diego",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Log("Create Diego exception: " + ex);
        }
    }


    private void ReloadOpenProjectAfterSectorWrite(string destination)
    {
        if (string.IsNullOrWhiteSpace(_projectDir) || !Directory.Exists(_projectDir)) return;
        string? projectFile = Directory.GetFiles(_projectDir, "*.prj", SearchOption.TopDirectoryOnly).SingleOrDefault();
        if (string.IsNullOrWhiteSpace(projectFile) || !File.Exists(projectFile)) return;
        _sectorRevealAfterOpen = NormPath(destination);
        OpenProject(projectFile);
    }

    private string? ResolveDiegoDataRoot()
    {
        static bool HasFactorySources(string root)
        {
            string[] required =
            {
                Path.Combine("Templates", "NPC", "Welt_Charaktere", "Vier_Freunde_Diego.tple"),
                Path.Combine("Templates", "Navigation", "Navigation", "Nav_Freepoints_Stand.tple"),
                Path.Combine("Templates", "NPC", "__Master_Humans", "HumanBodyParts__Heros_Head_Diego.tple"),
                Path.Combine("Templates", "NPC", "__Master_Humans", "HumanBodyParts_Body_Body_Out_Novice_02.tple"),
                Path.Combine("Projects_compiled", "G3_World_01", "Myrtana", "Vangard_City", "G3_Myrtana_01_Vangard_NPC_01", "G3_Myrtana_01_Vangard_NPC_01.lrentdat")
            };
            return required.All(p => File.Exists(Path.Combine(root, p)));
        }

        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(_saveDataFolder)) candidates.Add(_saveDataFolder);
        try { candidates.AddRange(_resolver.Roots); } catch { }
        foreach (string candidate in candidates.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                string full = Path.GetFullPath(candidate);
                if (HasFactorySources(full)) return full;
            }
            catch { }
        }
        return null;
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
                if (string.IsNullOrWhiteSpace(entry)) continue;
                string registeredName = entry.Trim();
                if (!registeredName.EndsWith(".lrentdat", StringComparison.OrdinalIgnoreCase))
                    registeredName += ".lrentdat";
                string normalized = registeredName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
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
