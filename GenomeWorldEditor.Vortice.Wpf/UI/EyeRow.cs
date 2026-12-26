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

internal sealed class EyeRow : System.ComponentModel.INotifyPropertyChanged
{
    public enum Kind { SceneItem, SourceFile, LandscapeFile, SectorFile, Folder, Entity }
    public string Label { get; private set; }
    public string Key { get; }
    public string Leaf { get; }
    public string Tag { get; }
    public string Detail { get; }
    public string ManifestSummary { get; private set; } = "";
    public int Depth { get; }
    public System.Windows.Thickness Indent => new(Depth * 14, 0, 0, 0);
    public int SceneIndex { get; set; }
    public Kind Mode { get; }
    public bool Hidden { get; private set; }
    public string EyeGlyph => Tag.StartsWith("manifest-", System.StringComparison.Ordinal) ? "" : Hidden ? "\uED1A" : "\uE890";
    public bool Open { get; private set; }
    public bool Twist { get; }
    public bool Assign { get; private set; }
    public System.Windows.Visibility TwistVisibility => Twist ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public System.Windows.Visibility AssignVisibility => Assign ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public string TwistGlyph => Open ? "\u25BC" : "\u25B6";
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public EyeRow(string label, string key, int sceneIndex, Kind mode, bool hidden, int depth = 0, string? leaf = null, bool open = false, bool twist = false, string? tag = null, string? detail = null)
    {
        Label = label ?? "";
        Key = key ?? "";
        SceneIndex = sceneIndex;
        Mode = mode;
        Hidden = hidden;
        Depth = depth;
        Leaf = leaf ?? "";
        Tag = tag ?? "";
        Detail = string.IsNullOrWhiteSpace(detail) ? (Key ?? "") : detail;
        Open = open;
        Twist = twist || mode == Kind.Folder;
    }

    public void SetManifestSummary(string summary)
    {
        summary ??= "";
        if (ManifestSummary == summary) return;
        ManifestSummary = summary;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(ManifestSummary)));
    }

    public void SetOpen(bool open)
    {
        if (Open == open) return;
        Open = open;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(TwistGlyph)));
    }

    public void SetLabel(string label)
    {
        label ??= "";
        if (Label == label) return;
        Label = label;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Label)));
    }

    public void SetHidden(bool hidden)
    {
        if (Hidden == hidden) return;
        Hidden = hidden;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(EyeGlyph)));
    }

    public void SetAssign(bool on)
    {
        if (Assign == on) return;
        Assign = on;
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(AssignVisibility)));
    }
}
