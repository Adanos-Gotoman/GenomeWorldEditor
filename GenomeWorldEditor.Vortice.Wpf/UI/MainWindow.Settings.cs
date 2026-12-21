using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private string SettingsFilePath => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gwe_settings.txt");

    private void LoadSettings()
    {
        try
        {
            string[] candidates = new[]
            {
                SettingsFilePath,
                System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_logFile) ?? AppDomain.CurrentDomain.BaseDirectory, "gwe_settings.txt"),
                System.IO.Path.Combine(Environment.CurrentDirectory, "gwe_settings.txt"),
            };
            string? found = candidates.FirstOrDefault(System.IO.File.Exists);
            if (found == null) return;
            _savedDocks.Clear();
            _savedLayouts.Clear();
            _uiPrefs.Clear();
            foreach (var line in System.IO.File.ReadAllLines(found))
            {
                if (line.StartsWith("root=", StringComparison.OrdinalIgnoreCase))
                {
                    var p = line.Substring(5).Trim();
                    if (Directory.Exists(p)) _resolver.AddRoot(p);
                }
                else if (line.StartsWith("docklayout=", StringComparison.OrdinalIgnoreCase))
                {
                    var body = line.Substring(11).Trim();
                    int colon = body.IndexOf(':');
                    if (colon > 0) _savedLayouts[body.Substring(0, colon)] = body.Substring(colon + 1);
                }
                else if (line.StartsWith("dock=", StringComparison.OrdinalIgnoreCase))
                {
                    var body = line.Substring(5).Trim();
                    int colon = body.IndexOf(':');
                    if (colon > 0) _savedDocks[body.Substring(0, colon)] = body.Substring(colon + 1);
                }
                else
                    TakeUiPref(line);
            }
            Log($"Settings loaded: {found} roots={_resolver.Roots.Count} docks={_savedDocks.Count}");
        }
        catch { }
    }

    private void SaveSettings()
    {
        try
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var r in _resolver.Roots.Distinct(StringComparer.OrdinalIgnoreCase))
                lines.Add("root=" + r);
            if (_browserRoot != null) lines.Add("browserroot=" + _browserRoot);
            AppendDockLines(lines);
            AppendUiLines(lines);
            System.IO.File.WriteAllLines(SettingsFilePath, lines);
        }
        catch { }
    }

    private static readonly string[] UiPrefKeys = { "win", "datasort", "dataicons", "hidelrgeo", "secfocus", "navmesh", "camdst", "camspd", "tex", "collider", "bbox", "wire", "wireall", "gizmo", "gizmode", "show", "browserroot", "savedata", "saveover", "theme" };

    private void TakeUiPref(string line)
    {
        int eq = line.IndexOf('=');
        if (eq <= 0) return;
        string key = line.Substring(0, eq).Trim();
        string val = line.Substring(eq + 1).Trim();
        if (key.Equals("docksize", StringComparison.OrdinalIgnoreCase))
        {
            int colon = val.IndexOf(':');
            if (colon > 0) _uiPrefs["docksize:" + val.Substring(0, colon).Trim().ToLowerInvariant()] = val.Substring(colon + 1).Trim();
            return;
        }
        for (int i = 0; i < UiPrefKeys.Length; i++)
        {
            if (key.Equals(UiPrefKeys[i], StringComparison.OrdinalIgnoreCase))
            {
                _uiPrefs[UiPrefKeys[i]] = val;
                return;
            }
        }
    }

    private void ApplyUiChrome()
    {
        ApplySavePrefs();
        // Legacy settings only stored the game folder and the resolver's ordered roots.
        _browserRoot = _uiPrefs.TryGetValue("browserroot", out var selected) && Path.IsPathFullyQualified(selected)
            ? selected
            : !string.IsNullOrWhiteSpace(_saveDataFolder) ? _saveDataFolder : _resolver.Roots.FirstOrDefault();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            if (_uiPrefs.TryGetValue("win", out var win))
            {
                var p = win.Split(',');
                if (p.Length >= 4
                    && double.TryParse(p[0], System.Globalization.NumberStyles.Float, inv, out double x)
                    && double.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out double y)
                    && double.TryParse(p[2], System.Globalization.NumberStyles.Float, inv, out double w)
                    && double.TryParse(p[3], System.Globalization.NumberStyles.Float, inv, out double h)
                    && w >= 640 && h >= 480)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = x;
                    Top = y;
                    Width = w;
                    Height = h;
                    if (p.Length >= 5 && p[4].Trim().Equals("Maximized", StringComparison.OrdinalIgnoreCase))
                        WindowState = WindowState.Maximized;
                }
            }
        }
        catch { }
        try
        {
            ApplyDockPref("left", ColDockLeft, null, 40);
            ApplyDockPref("right", ColDockRight, null, 40);
            ApplyDockPref("top", null, RowDockTop, 24);
            ApplyDockPref("bottom", null, RowDockBottom, 24);
            ApplyDockPref("outertop", null, RowDockOuterTop, 24);
            ApplyDockPref("outerbottom", null, RowDockOuterBottom, 24);
        }
        catch { }
        try
        {
            if (_uiPrefs.TryGetValue("datasort", out var sort) && (sort == "name" || sort == "size" || sort == "format"))
            {
                _dataSortMode = sort;
                BtnDataSort.Content = sort switch { "size" => "⇅ Size", "format" => "⇅ Format", _ => "⇅ Name" };
            }
            if (_uiPrefs.TryGetValue("dataicons", out var icons) && PrefOn(icons))
            {
                BtnDataIcons.IsChecked = true;
                ApplyBrowserView(true);
            }
            if (_uiPrefs.TryGetValue("hidelrgeo", out var hide))
                ChkHideLrgeo.IsChecked = PrefOn(hide);
            if (_uiPrefs.TryGetValue("secfocus", out var secFocus))
                ChkSectorAutofocus.IsChecked = PrefOn(secFocus);
            bool navOn = _uiPrefs.TryGetValue("navmesh", out var nav) && PrefOn(nav);
            _uiPrefs.TryGetValue("navpart", out var navPart);
            _navMode = !navOn ? NavMode.Off : navPart == "sheet" ? NavMode.Sheet : navPart == "points" ? NavMode.Points : NavMode.All;
            _syncNav = true;
            BtnNavMap.IsChecked = _navMode != NavMode.Off;
            MeshViewport.NavVisible = false;
            _syncNav = false;
            if (_uiPrefs.TryGetValue("camdst", out var dst) && double.TryParse(dst, System.Globalization.NumberStyles.Float, inv, out double cam))
                CullRadiusSlider.Value = Math.Clamp(cam, CullRadiusSlider.Minimum, CullRadiusSlider.Maximum);
            if (_uiPrefs.TryGetValue("camspd", out var spd) && double.TryParse(spd, System.Globalization.NumberStyles.Float, inv, out double fly))
                FlySpeedSlider.Value = Math.Clamp(fly, FlySpeedSlider.Minimum, FlySpeedSlider.Maximum);
            ApplyTogglePref("tex", BtnTex, v => MeshViewport.ShowTextures = v);
            ApplyTogglePref("collider", BtnCollider, v => MeshViewport.ShowActorColliders = v);
            ApplyTogglePref("bbox", BtnBBox, v => MeshViewport.ShowBBox = v);
            ApplyTogglePref("wire", BtnWire, v => MeshViewport.ShowWireframe = v);
            ApplyTogglePref("wireall", BtnWireAll, v => MeshViewport.ShowWireframeAll = v);
            if (_uiPrefs.TryGetValue("gizmo", out var gizmo))
            {
                _worldGizmoWanted = PrefOn(gizmo);
                bool show = _worldGizmoWanted && _activeTab == "world";
                MeshViewport.ShowGizmo = show;
                BtnGizmo.IsChecked = show;
                GizmoModePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_uiPrefs.TryGetValue("gizmode", out var mode))
            {
                MeshViewport.GizmoMode = mode switch
                {
                    "rotate" => MeshViewport.GizmoModeKind.Rotate,
                    "scale" => MeshViewport.GizmoModeKind.Scale,
                    _ => MeshViewport.GizmoModeKind.Move
                };
                if (MeshViewport.ShowGizmo) MarkGizmoMode();
            }
            if (_uiPrefs.TryGetValue("show", out var showFlags))
            {
                var set = new System.Collections.Generic.HashSet<string>(showFlags.Split(','), StringComparer.OrdinalIgnoreCase);
                MeshViewport.ShowActors = set.Contains("actor");
                MeshViewport.ShowNodes = set.Contains("node");
                MeshViewport.ShowEntities = set.Contains("entity");
                MeshViewport.ShowTrees = set.Contains("tree");
                MeshViewport.ShowGrass = set.Contains("grass");
            }
            bool light = _uiPrefs.TryGetValue("theme", out var theme) && theme.Equals("light", StringComparison.OrdinalIgnoreCase);
            UiTheme.SetLight(light);
            if (MenuLightTheme != null) MenuLightTheme.IsChecked = light;
            SetMainTab(_activeTab);
        }
        catch { }
    }

    private void ApplyDockPref(string edge, ColumnDefinition? col, RowDefinition? row, double min)
    {
        if (!_uiPrefs.TryGetValue("docksize:" + edge, out var text)) return;
        if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double px) || px < min) return;
        if (col != null) col.Width = new GridLength(px);
        if (row != null) row.Height = new GridLength(px);
    }

    private void ApplyTogglePref(string key, System.Windows.Controls.Primitives.ToggleButton button, Action<bool> apply)
    {
        if (!_uiPrefs.TryGetValue(key, out var text)) return;
        bool on = PrefOn(text);
        button.IsChecked = on;
        apply(on);
    }

    private static bool PrefOn(string text) => text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase);

    private void AppendUiLines(System.Collections.Generic.List<string> lines)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            Rect b = WindowState == WindowState.Minimized ? RestoreBounds : new Rect(Left, Top, Width, Height);
            string state = WindowState == WindowState.Maximized ? "Maximized" : "Normal";
            if (b.Width >= 640 && b.Height >= 480)
                lines.Add(string.Format(inv, "win={0:0},{1:0},{2:0},{3:0},{4}", b.Left, b.Top, b.Width, b.Height, state));
            void Dock(string edge, GridLength len, double min)
            {
                if (len.GridUnitType == GridUnitType.Pixel && len.Value >= min)
                    lines.Add(string.Format(inv, "docksize={0}:{1:0.#}", edge, len.Value));
            }
            Dock("left", ColDockLeft.Width, 40);
            Dock("right", ColDockRight.Width, 40);
            Dock("top", RowDockTop.Height, 24);
            Dock("bottom", RowDockBottom.Height, 24);
            Dock("outertop", RowDockOuterTop.Height, 24);
            Dock("outerbottom", RowDockOuterBottom.Height, 24);
            lines.Add("datasort=" + _dataSortMode);
            lines.Add("dataicons=" + (BtnDataIcons.IsChecked == true ? "1" : "0"));
            lines.Add("hidelrgeo=" + (ChkHideLrgeo.IsChecked == true ? "1" : "0"));
            lines.Add("secfocus=" + (ChkSectorAutofocus.IsChecked == true ? "1" : "0"));
            lines.Add("navmesh=" + (_navMode != NavMode.Off ? "1" : "0"));
            lines.Add("navpart=" + (_navMode == NavMode.Sheet ? "sheet" : _navMode == NavMode.Points ? "points" : "all"));
            lines.Add(string.Format(inv, "camdst={0:0}", CullRadiusSlider.Value));
            lines.Add(string.Format(inv, "camspd={0:0}", FlySpeedSlider.Value));
            lines.Add("tex=" + (BtnTex.IsChecked == true ? "1" : "0"));
            lines.Add("collider=" + (BtnCollider.IsChecked == true ? "1" : "0"));
            lines.Add("bbox=" + (BtnBBox.IsChecked == true ? "1" : "0"));
            lines.Add("wire=" + (BtnWire.IsChecked == true ? "1" : "0"));
            lines.Add("wireall=" + (BtnWireAll.IsChecked == true ? "1" : "0"));
            lines.Add("gizmo=" + (_worldGizmoWanted ? "1" : "0"));
            string gizmode = MeshViewport.GizmoMode switch
            {
                MeshViewport.GizmoModeKind.Rotate => "rotate",
                MeshViewport.GizmoModeKind.Scale => "scale",
                _ => "move"
            };
            lines.Add("gizmode=" + gizmode);
            var shown = new System.Collections.Generic.List<string>();
            if (MeshViewport.ShowActors) shown.Add("actor");
            if (MeshViewport.ShowNodes) shown.Add("node");
            if (MeshViewport.ShowEntities) shown.Add("entity");
            if (MeshViewport.ShowTrees) shown.Add("tree");
            if (MeshViewport.ShowGrass) shown.Add("grass");
            lines.Add("show=" + string.Join(",", shown));
            if (!string.IsNullOrWhiteSpace(_saveDataFolder))
                lines.Add("savedata=" + _saveDataFolder);
            lines.Add("saveover=" + (_saveOverwrite ? "1" : "0"));
            lines.Add("theme=" + (UiTheme.Light ? "light" : "dark"));
        }
        catch { }
    }

    private void ApplySavePrefs()
    {
        if (_uiPrefs.TryGetValue("savedata", out var folder) && System.IO.Directory.Exists(folder))
            _saveDataFolder = folder;
        _saveOverwrite = _uiPrefs.TryGetValue("saveover", out var over) && PrefOn(over);
        try
        {
            if (MenuSaveOverwrite != null) MenuSaveOverwrite.IsChecked = _saveOverwrite;
            RefreshSaveFolderHeader();
        }
        catch { }
    }

    private void RefreshSaveFolderHeader()
    {
        if (MenuSaveDataFolder == null) return;
        MenuSaveDataFolder.Header = "Set game Data folder";
    }

    private void ChooseSaveDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Set game Data folder" };
        if (System.IO.Directory.Exists(_saveDataFolder)) dlg.InitialDirectory = _saveDataFolder;
        if (dlg.ShowDialog(this) != true) return;
        string folder = dlg.FolderName ?? "";
        if (!System.IO.Directory.Exists(folder)) return;
        _saveDataFolder = folder;
        SelectBrowserRoot(folder);
        RefreshSaveFolderHeader();
        SaveSettings();
        Log("Set game Data folder: " + folder);
        ShowGameDataFolder();
    }

    private void ShowGameDataFolder()
    {
        if (string.IsNullOrWhiteSpace(_saveDataFolder) || !System.IO.Directory.Exists(_saveDataFolder)) return;
        try { FocusDockTab(TabData); } catch { }
        try { DataBrowserRefresh_Click(this, new RoutedEventArgs()); } catch { }
    }

    private void LightTheme_Click(object sender, RoutedEventArgs e)
    {
        UiTheme.SetLight(MenuLightTheme.IsChecked == true);
        SetMainTab(_activeTab);
        SaveSettings();
    }

    private void SaveOverwrite_Click(object sender, RoutedEventArgs e)
    {
        _saveOverwrite = MenuSaveOverwrite.IsChecked == true;
        SaveSettings();
        Log(_saveOverwrite
            ? "Allow autosave data: Save world looks up each file name and shows the folder before it writes."
            : "Allow autosave data is off. Save world asks for a path again.");
    }
}
