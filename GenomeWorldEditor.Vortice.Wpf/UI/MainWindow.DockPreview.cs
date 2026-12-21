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
    private DockTarget? _dockTarget;
    private Window? _dockPreviewWin;
    private const double DockSideBand = 168;
    private const double DockBarBand = 120;
    private const double DockEdgeSlim = 24;
    private const double DockViewportBand = 120;

    private DockTarget? DockTargetUnderCursor()
    {
        if (!TryHostPoint(WorldViewPanel, out var local)) return null;
        double w = WorldViewPanel.ActualWidth;
        double h = WorldViewPanel.ActualHeight;
        if (w < 10 || h < 10) return null;
        const double slack = 28;
        if (local.X < -slack || local.Y < -slack || local.X > w + slack || local.Y > h + slack) return null;

        double leftW = ColDockLeft.ActualWidth + SplitColLeft.ActualWidth;
        double rightW = ColDockRight.ActualWidth + SplitColRight.ActualWidth;
        bool inCenter = local.X >= leftW && local.X <= w - rightW;
        double distL = local.X;
        double distR = w - local.X;
        double distT = local.Y;
        double distB = h - local.Y;
        double slimT = RegionOccupied("outertop") ? DockEdgeSlim : 32;
        double slimB = RegionOccupied("outerbottom") ? DockEdgeSlim : 32;
        double bandT = RegionOccupied("top") ? DockEdgeSlim : DockBarBand;
        double bandB = RegionOccupied("bottom") ? DockEdgeSlim : DockBarBand;
        double bandL = RegionOccupied("left") ? DockEdgeSlim : DockSideBand;
        double bandR = RegionOccupied("right") ? DockEdgeSlim : DockSideBand;

        if (distB <= slimB && distB <= distL && distB <= distR) return EdgeSlot("outerbottom");
        if (distT <= slimT && distT <= distL && distT <= distR) return EdgeSlot("outertop");

        if (TryGroup(local, out var edgeHit, out var tabs, out var grect) && tabs != null)
            return new DockTarget { Edge = edgeHit, Place = Zone(edgeHit, grect, local), Group = tabs };

        if (inCenter && distB <= bandB && distB <= distL && distB <= distR) return EdgeSlot("bottom");
        if (inCenter && distT <= bandT && distT <= distL && distT <= distR) return EdgeSlot("top");
        if (distL <= bandL && distL <= distR && distL <= distT && distL <= distB) return EdgeSlot("left");
        if (distR <= bandR && distR <= distT && distR <= distB) return EdgeSlot("right");
        return null;
    }

    private DockTarget EdgeSlot(string edge)
    {
        if (!RegionOccupied(edge)) return new DockTarget { Edge = edge, Place = "fill" };
        string place = edge switch
        {
            "top" or "outertop" => "below",
            "bottom" or "outerbottom" => "above",
            _ => "tab"
        };
        return new DockTarget { Edge = edge, Place = place };
    }

    private DockTarget ViewportEdge(string edge)
    {
        if (!RegionOccupied(edge)) return new DockTarget { Edge = edge, Place = "fill" };
        if (edge == "left" || edge == "right") return new DockTarget { Edge = edge, Place = "tab" };
        return new DockTarget { Edge = edge, Place = edge == "top" ? "below" : "above" };
    }

    private static string Zone(string edge, Rect group, Point p)
    {
        double x = group.Width < 1 ? 0.5 : (p.X - group.X) / group.Width;
        double y = group.Height < 1 ? 0.5 : (p.Y - group.Y) / group.Height;
        const double band = 0.26;
        if (edge == "left" || edge == "right")
        {
            if (y < band) return "above";
            if (y > 1 - band) return "below";
            return "tab";
        }
        double best = band;
        string place = "tab";
        void Take(double dist, string name)
        {
            if (dist < best) { best = dist; place = name; }
        }
        Take(y, "above");
        Take(1 - y, "below");
        Take(x, "left");
        Take(1 - x, "right");
        return place;
    }

    private bool TryGroup(Point local, out string edge, out TabControl? tabs, out Rect rect)
    {
        edge = "";
        tabs = null;
        rect = Rect.Empty;
        double bestArea = double.MaxValue;
        foreach (var name in DockEdges)
        {
            if (!_dockRoot.TryGetValue(name, out var root)) continue;
            foreach (var leaf in Enumerate(root))
            {
                if (leaf.Tabs.Items.Count == 0) continue;
                if (!TryPanelRect(leaf.Tabs, out var r) || !r.Contains(local)) continue;
                double area = r.Width * r.Height;
                if (area >= bestArea) continue;
                bestArea = area;
                edge = name;
                tabs = leaf.Tabs;
                rect = r;
            }
        }
        if (tabs != null) return true;
        double bestDist = 10;
        foreach (var name in DockEdges)
        {
            if (!_dockRoot.TryGetValue(name, out var root)) continue;
            if (!TryPanelRect(HostGrid(name), out var host) || !host.Contains(local)) continue;
            foreach (var leaf in Enumerate(root))
            {
                if (leaf.Tabs.Items.Count == 0) continue;
                if (!TryPanelRect(leaf.Tabs, out var r)) continue;
                double dist = DistToRect(r, local);
                if (dist >= bestDist) continue;
                bestDist = dist;
                edge = name;
                tabs = leaf.Tabs;
                rect = r;
            }
        }
        return tabs != null;
    }

    private static double DistToRect(Rect r, Point p)
    {
        double dx = p.X < r.Left ? r.Left - p.X : p.X > r.Right ? p.X - r.Right : 0;
        double dy = p.Y < r.Top ? r.Top - p.Y : p.Y > r.Bottom ? p.Y - r.Bottom : 0;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private bool TryPanelRect(FrameworkElement el, out Rect rect)
    {
        rect = Rect.Empty;
        try
        {
            if (el == null || !el.IsVisible || el.ActualWidth < 2 || el.ActualHeight < 2) return false;
            if (PresentationSource.FromVisual(el) == null) return false;
            var origin = el.TranslatePoint(new Point(0, 0), WorldViewPanel);
            rect = new Rect(origin, new Size(el.ActualWidth, el.ActualHeight));
            return true;
        }
        catch { return false; }
    }

    private void HideDockPreview()
    {
        try { DockPreview.Visibility = Visibility.Collapsed; } catch { }
        try { _dockPreviewWin?.Hide(); } catch { }
    }

    private void PrepareDockPreview()
    {
        try
        {
            var win = EnsureDockPreviewWin();
            ParkDockPreview(win);
            if (!win.IsVisible) win.Show();
        }
        catch { }
    }

    private static void ParkDockPreview(Window win)
    {
        win.Left = -20000;
        win.Top = -20000;
        win.Width = 8;
        win.Height = 8;
    }

    private void ShowDockPreview(DockTarget? target)
    {
        var win = _dockPreviewWin;
        if (win == null) return;
        if (target == null || !TryPreviewRect(target, out var r))
        {
            try { ParkDockPreview(win); } catch { }
            return;
        }
        try
        {
            DockPreview.Visibility = Visibility.Collapsed;
            var tl = DipFromScreen(WorldViewPanel.PointToScreen(new Point(r.X, r.Y)));
            var br = DipFromScreen(WorldViewPanel.PointToScreen(new Point(r.Right, r.Bottom)));
            win.Left = tl.X;
            win.Top = tl.Y;
            win.Width = Math.Max(8, br.X - tl.X);
            win.Height = Math.Max(8, br.Y - tl.Y);
        }
        catch { try { ParkDockPreview(win); } catch { } }
    }

    private Window EnsureDockPreviewWin()
    {
        if (_dockPreviewWin != null) return _dockPreviewWin;
        var win = new Window
        {
            Owner = this,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            ShowActivated = false,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
            Focusable = false,
            IsHitTestVisible = false,
            Content = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xC5, 0x6A, 0x22)),
                BorderThickness = new Thickness(3),
                Background = new SolidColorBrush(Color.FromArgb(0x66, 0xC5, 0x6A, 0x22)),
                IsHitTestVisible = false
            }
        };
        win.SourceInitialized += (_, _) => MakeClickThrough(win);
        _dockPreviewWin = win;
        return win;
    }

    private static void MakeClickThrough(Window win)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
        if (hwnd == IntPtr.Zero) return;
        const int GWL_EXSTYLE = -20;
        const long WS_EX_TRANSPARENT = 0x20;
        const long WS_EX_NOACTIVATE = 0x08000000;
        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));
    }

    private Point DipFromScreen(Point screenPx)
    {
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget == null) return screenPx;
        return src.CompositionTarget.TransformFromDevice.Transform(screenPx);
    }

    private bool TryPreviewRect(DockTarget target, out Rect rect)
    {
        rect = Rect.Empty;
        double w = WorldViewPanel.ActualWidth;
        double h = WorldViewPanel.ActualHeight;
        if (w < 10 || h < 10) return false;
        if (target.Group != null && TryPanelRect(target.Group, out var group))
        {
            rect = target.Place switch
            {
                "above" => new Rect(group.X, group.Y, group.Width, Math.Max(28, group.Height * 0.5)),
                "below" => new Rect(group.X, group.Y + group.Height * 0.5, group.Width, Math.Max(28, group.Height * 0.5)),
                "left" => new Rect(group.X, group.Y, Math.Max(28, group.Width * 0.5), group.Height),
                "right" => new Rect(group.X + group.Width * 0.5, group.Y, Math.Max(28, group.Width * 0.5), group.Height),
                _ => Inset(group, 8)
            };
            return Clamp(ref rect, w, h);
        }
        if ((target.Place == "above" || target.Place == "below" || target.Place == "left" || target.Place == "right")
            && TryPanelRect(HostGrid(target.Edge), out var host) && host.Width > 20 && host.Height > 20)
        {
            double bandH = Math.Max(36, host.Height * 0.45);
            double bandW = Math.Max(36, host.Width * 0.45);
            rect = target.Place switch
            {
                "above" => new Rect(host.X, host.Y, host.Width, bandH),
                "below" => new Rect(host.X, host.Bottom - bandH, host.Width, bandH),
                "left" => new Rect(host.X, host.Y, bandW, host.Height),
                _ => new Rect(host.Right - bandW, host.Y, bandW, host.Height)
            };
            return Clamp(ref rect, w, h);
        }
        if (RegionOccupied(target.Edge))
        {
            var leaf = FirstOccupied(target.Edge);
            if (leaf != null && TryPanelRect(leaf.Tabs, out var taken))
            {
                rect = Inset(taken, 8);
                return Clamp(ref rect, w, h);
            }
        }
        rect = EmptyStrip(target.Edge, w, h);
        return Clamp(ref rect, w, h);
    }

    private Rect EmptyStrip(string edge, double w, double h)
    {
        double topOut = RowDockOuterTop.ActualHeight + SplitRowOuterTop.ActualHeight;
        double botOut = RowDockOuterBottom.ActualHeight + SplitRowOuterBottom.ActualHeight;
        double leftW = ColDockLeft.ActualWidth + SplitColLeft.ActualWidth;
        double rightW = ColDockRight.ActualWidth + SplitColRight.ActualWidth;
        double midY = topOut;
        double midH = Math.Max(8, h - topOut - botOut);
        double centerW = Math.Max(8, w - leftW - rightW);
        return edge switch
        {
            "left" => new Rect(0, midY, Math.Min(DockSideBand, w), midH),
            "right" => new Rect(Math.Max(0, w - DockSideBand), midY, Math.Min(DockSideBand, w), midH),
            "outertop" => new Rect(0, 0, w, Math.Min(DockBarBand, h)),
            "outerbottom" => new Rect(0, Math.Max(0, h - DockBarBand), w, Math.Min(DockBarBand, h)),
            "top" => new Rect(leftW, midY, centerW, Math.Min(DockBarBand, midH)),
            _ => new Rect(leftW, Math.Max(0, h - botOut - DockBarBand), centerW, Math.Min(DockBarBand, midH))
        };
    }

    private static Rect Inset(Rect r, double m)
    {
        if (r.Width < m * 3 || r.Height < m * 3) return r;
        return new Rect(r.X + m, r.Y + m, r.Width - m * 2, r.Height - m * 2);
    }

    private static bool Clamp(ref Rect r, double w, double h)
    {
        r = Rect.Intersect(r, new Rect(0, 0, w, h));
        return !r.IsEmpty && r.Width >= 4 && r.Height >= 4;
    }
}
