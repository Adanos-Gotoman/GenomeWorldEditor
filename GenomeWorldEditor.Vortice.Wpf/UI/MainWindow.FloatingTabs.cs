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
    private readonly System.Collections.Generic.Dictionary<Window, TabItem> _floatTabs = new();
    private readonly System.Collections.Generic.Dictionary<IntPtr, Window> _floatHwnd = new();
    private bool _closingDock;
    private bool _dockApplying;

    private TabItem? _headerDragTab;
    private System.Windows.Point _headerDragStart;
    private bool _headerDragArmed;

    private void ToolsButton_Click(object sender, RoutedEventArgs e)
    {
        SetMainTab("world");
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (TabWorldBtn?.ContextMenu == null) return;
            TabWorldBtn.ContextMenu.PlacementTarget = TabWorldBtn;
            TabWorldBtn.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            TabWorldBtn.ContextMenu.IsOpen = true;
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void ToolsOpen_Click(object sender, RoutedEventArgs e)
    {
        SetMainTab("world");
        string tag = (sender as FrameworkElement)?.Tag as string ?? "";
        TabItem? tab = TabById(tag);
        if (tab == null) return;
        FloatTab(tab, center: true, followMouse: false);
        if (tag == "data" && DataList.Items.Count == 0) DataBrowserRefresh_Click(sender, e);
    }

    private void FocusDockTab(TabItem tab)
    {
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, tab)) continue;
            if (kv.Key.WindowState == WindowState.Minimized) kv.Key.WindowState = WindowState.Normal;
            kv.Key.Activate();
            return;
        }
        var host = HostOf(tab);
        if (host == null) { FloatTab(tab, center: true, followMouse: false); return; }
        SetMainTab("world");
        host.SelectedItem = tab;
    }

    private void WorldAdminTabs_HeaderDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _headerDragArmed = false;
        _headerDragTab = null;
        if (e.ChangedButton != System.Windows.Input.MouseButton.Left) return;
        if (sender is not IInputElement host) return;
        if (!TryAdminTabHeader(e.OriginalSource as DependencyObject, out var tab)) return;
        _headerDragTab = tab;
        _headerDragStart = e.GetPosition(host);
        _headerDragArmed = true;
    }

    private void WorldAdminTabs_HeaderMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_headerDragArmed || _headerDragTab == null) return;
        if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { _headerDragArmed = false; return; }
        if (sender is not IInputElement host) return;
        var p = e.GetPosition(host);
        if (Math.Abs(p.X - _headerDragStart.X) < 8 && Math.Abs(p.Y - _headerDragStart.Y) < 8) return;
        var tab = _headerDragTab;
        _headerDragArmed = false;
        _headerDragTab = null;
        FloatTab(tab, center: false, followMouse: true);
    }

    private void WorldAdminTabs_HeaderRight(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!TryAdminTabHeader(e.OriginalSource as DependencyObject, out var tab)) return;
        e.Handled = true;
        var menu = new ContextMenu { Background = UiTheme.Button, Foreground = UiTheme.Ink };
        var fl = new MenuItem { Header = "Float", Background = UiTheme.Button, Foreground = UiTheme.Ink };
        fl.Click += (_, _) => FloatTab(tab, center: true, followMouse: false);
        menu.Items.Add(fl);
        var cl = new MenuItem { Header = "Close", Background = UiTheme.Button, Foreground = UiTheme.Ink };
        cl.Click += (_, _) => HideDockTab(tab);
        menu.Items.Add(cl);
        menu.PlacementTarget = HostOf(tab) ?? WorldAdminTabs;
        menu.IsOpen = true;
    }

    private bool TryAdminTabHeader(DependencyObject? src, out TabItem tab)
    {
        tab = null!;
        if (src == null) return false;
        var found = new System.Collections.Generic.List<TabItem>();
        for (DependencyObject? d = src; d != null; d = ParentOf(d))
            if (d is TabItem ti) found.Add(ti);
        for (int i = found.Count - 1; i >= 0; i--)
        {
            if (HostOf(found[i]) == null) continue;
            if (found[i].Content is DependencyObject content && IsDescendant(content, src)) return false;
            tab = found[i];
            return true;
        }
        return false;
    }

    private static DependencyObject? ParentOf(DependencyObject d)
    {
        if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
            return VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
        return LogicalTreeHelper.GetParent(d);
    }

    private static bool IsDescendant(DependencyObject root, DependencyObject node)
    {
        for (DependencyObject? d = node; d != null; d = ParentOf(d))
            if (ReferenceEquals(d, root)) return true;
        return false;
    }

    private void FloatTab(TabItem tab, bool center, bool followMouse, double width = 440, double height = 680)
    {
        if (tab == null) return;
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, tab)) continue;
            if (kv.Key.WindowState == WindowState.Minimized) kv.Key.WindowState = WindowState.Normal;
            if (center && !followMouse) CenterOnMain(kv.Key);
            kv.Key.Activate();
            return;
        }
        if (tab.Content is not UIElement content) return;
        tab.Content = null;
        UndockTab(tab);
        var win = new Window
        {
            Title = tab.Header?.ToString() ?? "Panel",
            Width = width,
            Height = height,
            MinWidth = 280,
            MinHeight = 180,
            WindowStyle = WindowStyle.SingleBorderWindow,
            ResizeMode = ResizeMode.CanResize,
            ShowInTaskbar = true,
            Background = UiTheme.Window,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Content = content,
            Owner = this
        };
        _floatTabs[win] = tab;
        win.SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            _floatHwnd[hwnd] = win;
            System.Windows.Interop.HwndSource.FromHwnd(hwnd)?.AddHook(DockMoveHook);
        };
        win.Closing += (_, ev) =>
        {
            if (_closingDock) return;
            if ((tab.Tag as string) == "tool")
            {
                _floatTabs.Remove(win);
                HideDockPreview();
                return;
            }
            if (win.Content is UIElement content)
            {
                win.Content = null;
                tab.Content = content;
            }
            _floatTabs.Remove(win);
            HideDockPreview();
        };
        win.Closed += (_, _) =>
        {
            HideDockPreview();
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            _floatHwnd.Remove(hwnd);
            _floatTabs.Remove(win);
            if (!_closingDock && !_dockApplying) RefreshDockChrome();
        };
        CenterOnMain(win);
        if (followMouse || !center) PlaceAtCursor(win);
        win.Show();
        PrepareDockPreview();
        RefreshDockChrome();
        win.Activate();
        if (!followMouse)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (win.IsVisible) win.Activate();
            }));
            return;
        }
        try { System.Windows.Input.Mouse.Capture(null); } catch { }
        var handle = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        SendMessage(handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
    }

    private void CenterOnMain(Window win)
    {
        win.Left = this.Left + Math.Max(0, (this.ActualWidth - win.Width) / 2);
        win.Top = this.Top + Math.Max(0, (this.ActualHeight - win.Height) / 2);
    }

    private void PlaceAtCursor(Window win)
    {
        if (!GetCursorPos(out var wp)) return;
        var src = PresentationSource.FromVisual(this);
        Point dip = src?.CompositionTarget != null
            ? src.CompositionTarget.TransformFromDevice.Transform(new Point(wp.X, wp.Y))
            : new Point(wp.X, wp.Y);
        win.Left = dip.X - 48;
        win.Top = dip.Y - 16;
    }

    private void DockFloat(Window win, DockTarget target)
    {
        if (!_floatTabs.TryGetValue(win, out var tab)) return;
        if (win.Content is not UIElement content) return;
        HideDockPreview();
        win.Content = null;
        tab.Content = content;
        string edge = _dockPrimary.ContainsKey(target.Edge) ? target.Edge : "right";
        string place = target.Place;
        if (!DockHorizontalOk(edge) && (place == "left" || place == "right")) place = "tab";
        DockLeaf? leaf = null;
        if (place is "above" or "below" or "left" or "right")
        {
            var onto = LeafOf(target.Group);
            if (onto != null && onto.Tabs.Items.Count > 0 && ContainsLeaf(_dockRoot[edge], onto))
            {
                leaf = NewLeaf(edge);
                SplitBeside(edge, onto, leaf, place);
            }
            else if (target.Group == null && RegionOccupied(edge))
            {
                leaf = NewLeaf(edge);
                InsertAtEdge(edge, leaf, place);
            }
            else
            {
                leaf = FirstOccupied(edge) ?? _dockPrimary[edge];
                if (!ContainsLeaf(_dockRoot[edge], leaf)) _dockRoot[edge] = leaf;
            }
        }
        else
        {
            leaf = LeafOf(target.Group);
            if (leaf == null || !ContainsLeaf(_dockRoot[edge], leaf) || leaf.Tabs.Items.Count == 0)
                leaf = FirstOccupied(edge) ?? _dockPrimary[edge];
            if (!ContainsLeaf(_dockRoot[edge], leaf)) _dockRoot[edge] = leaf;
        }
        leaf ??= _dockPrimary[edge];
        MoveTab(leaf.Tabs, tab);
        _dockHome[tab] = edge;
        SetMainTab("world");
        _closingDock = true;
        try { win.Close(); }
        finally { _closingDock = false; }
        PruneEdge(edge);
        RealizeIfNeeded(edge);
        RefreshDockChrome();
    }

    private IntPtr DockMoveHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x0216 && msg != 0x0232) return IntPtr.Zero;
        _dockTarget = DockTargetUnderCursor();
        ShowDockPreview(_dockTarget);
        RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0100 | 0x0080);
        if (msg == 0x0232 && _dockTarget != null && _floatHwnd.TryGetValue(hwnd, out var win))
        {
            var target = _dockTarget;
            Dispatcher.BeginInvoke(new Action(() => DockFloat(win, target)));
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private void HideDockTab(TabItem tab)
    {
        Window? floating = null;
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, tab)) continue;
            floating = kv.Key;
            break;
        }
        if (floating != null)
        {
            if (floating.Content is UIElement content)
            {
                floating.Content = null;
                tab.Content = content;
            }
            _floatTabs.Remove(floating);
            _closingDock = true;
            try { floating.Close(); }
            finally { _closingDock = false; }
            RefreshDockChrome();
            return;
        }
        UndockTab(tab);
        RefreshDockChrome();
    }
}
