using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>
/// Top-down sector lattice. Filename x increases to the right, filename z increases up.
/// </summary>
public sealed class SectorCellMap : FrameworkElement
{
    static readonly Brush Back = Freeze(new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x14)));
    static readonly Brush HintBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)));
    static readonly Brush AxisBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)));
    static readonly Brush SelectFill = Freeze(new SolidColorBrush(Color.FromArgb(0x66, 0xC5, 0x6A, 0x22)));
    static readonly Pen GridPen = FreezePen(Color.FromRgb(0x6E, 0x6E, 0x6E), 1);
    static readonly Pen HoverPen = FreezePen(Color.FromRgb(0xE0, 0xA0, 0x60), 1.5);
    static readonly Pen SelectPen = FreezePen(Color.FromRgb(0xC5, 0x6A, 0x22), 2);
    static readonly Pen FootPen = FreezePen(Color.FromRgb(0xD6, 0xD6, 0xD6), 1, DashStyles.Dash);
    static readonly Typeface HintFace = new("Segoe UI");

    const double ZoomMin = 1;
    const double ZoomMax = 64;

    SectorCell[] _cells = Array.Empty<SectorCell>();
    int _pick = -1;
    int _hover = -1;
    SectorFootprint? _foot;
    bool _showAll;
    bool _fitted;
    bool _panning;
    Point _panLast;
    double _fitW, _fitH;
    double _minX, _minZ, _spanX, _spanZ, _baseScale, _scale, _ox, _oy;
    double _zoom = 1;

    public event Action<int>? CellChosen;

    public SectorCellMap()
    {
        ClipToBounds = true;
        SnapsToDevicePixels = true;
    }

    public bool ShowAll
    {
        get => _showAll;
        set
        {
            if (_showAll == value) return;
            _showAll = value;
            InvalidateVisual();
        }
    }

    public void SetCells(IReadOnlyList<SectorCell> cells, bool showAll)
    {
        _cells = cells == null || cells.Count == 0 ? Array.Empty<SectorCell>() : new List<SectorCell>(cells).ToArray();
        _showAll = showAll;
        _pick = -1;
        _hover = -1;
        _foot = null;
        _zoom = 1;
        _fitted = false;
        InvalidateVisual();
    }

    public void Select(int index, SectorFootprint? footprint)
    {
        _pick = index >= 0 && index < _cells.Length ? index : -1;
        _foot = footprint;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double w = double.IsInfinity(availableSize.Width) ? 0 : Math.Max(0, availableSize.Width);
        double h = double.IsInfinity(availableSize.Height) ? 0 : Math.Max(0, availableSize.Height);
        return new Size(w, h);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var view = new Rect(0, 0, ActualWidth, ActualHeight);
        if (view.Width < 1 || view.Height < 1) return;
        dc.DrawRectangle(Back, null, view);
        if (_cells.Length == 0)
        {
            DrawHint(dc, view, "Sector viewer");
            return;
        }
        Fit(view);
        if (_showAll)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (i == _pick) continue;
                dc.DrawRectangle(null, GridPen, WorldRect(_cells[i].MinX, _cells[i].MinZ, _cells[i].MaxX, _cells[i].MaxZ));
            }
        }
        if (_hover >= 0 && _hover != _pick)
        {
            var h = _cells[_hover];
            dc.DrawRectangle(null, HoverPen, WorldRect(h.MinX, h.MinZ, h.MaxX, h.MaxZ));
        }
        if (_pick >= 0)
        {
            var c = _cells[_pick];
            dc.DrawRectangle(SelectFill, SelectPen, WorldRect(c.MinX, c.MinZ, c.MaxX, c.MaxZ));
            if (_foot is SectorFootprint f)
                dc.DrawRectangle(null, FootPen, WorldRect(f.MinX, f.MinZ, f.MaxX, f.MaxZ));
        }
        else if (!_showAll && _hover < 0)
            DrawHint(dc, view, "Select a sector, or turn on All bounds");
        var label = MakeText("x east    z north", 11, AxisBrush);
        dc.DrawText(label, new Point(8, view.Height - label.Height - 6));
        if (_zoom > 1.01)
        {
            var zoom = MakeText(_zoom.ToString("0.0", CultureInfo.InvariantCulture) + "x", 11, AxisBrush);
            dc.DrawText(zoom, new Point(8, 6));
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        int hit = HitAt(e.GetPosition(this));
        if (hit >= 0) CellChosen?.Invoke(hit);
        e.Handled = true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_cells.Length == 0 || ActualWidth < 1 || ActualHeight < 1) return;
        var view = new Rect(0, 0, ActualWidth, ActualHeight);
        Fit(view);
        var p = e.GetPosition(this);
        if (!ScreenToWorld(p, out float wx, out float wz)) return;
        double steps = e.Delta / 120.0;
        if (Math.Abs(steps) < 1e-6) return;
        double next = Math.Clamp(_zoom * Math.Pow(1.28, steps), ZoomMin, ZoomMax);
        e.Handled = true;
        if (next <= 1.001)
        {
            if (_zoom <= 1.001) return;
            _zoom = 1;
            _fitted = false;
            Fit(view);
            InvalidateVisual();
            return;
        }
        _zoom = next;
        _scale = _baseScale * _zoom;
        _ox = p.X - (wx - _minX) * _scale;
        _oy = p.Y - (_minZ + _spanZ - wz) * _scale;
        ClampPan(view.Width, view.Height);
        InvalidateVisual();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2)
        {
            ResetView();
            e.Handled = true;
            return;
        }
        BeginPan(e);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle) BeginPan(e);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) => EndPan(e);

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle) EndPan(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_cells.Length == 0) return;
        if (_panning)
        {
            var p = e.GetPosition(this);
            _ox += p.X - _panLast.X;
            _oy += p.Y - _panLast.Y;
            _panLast = p;
            ClampPan(ActualWidth, ActualHeight);
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        int hit = HitAt(e.GetPosition(this));
        if (hit == _hover) return;
        _hover = hit;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if (_hover < 0) return;
        _hover = -1;
        InvalidateVisual();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _panning = false;
        Cursor = null;
    }

    void BeginPan(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_cells.Length == 0 || ActualWidth < 1 || _zoom <= 1.001) return;
        _panning = true;
        _panLast = e.GetPosition(this);
        CaptureMouse();
        Cursor = Cursors.SizeAll;
    }

    void EndPan(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!_panning) return;
        _panning = false;
        Cursor = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    void ResetView()
    {
        _panning = false;
        Cursor = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (_zoom <= 1.001 && _fitted) return;
        _zoom = 1;
        _fitted = false;
        InvalidateVisual();
    }

    int HitAt(Point p)
    {
        if (_cells.Length == 0 || ActualWidth < 1 || ActualHeight < 1) return -1;
        Fit(new Rect(0, 0, ActualWidth, ActualHeight));
        if (!ScreenToWorld(p, out float wx, out float wz)) return -1;
        int hit = -1;
        float best = float.MaxValue;
        for (int i = 0; i < _cells.Length; i++)
        {
            var c = _cells[i];
            if (wx < c.MinX || wx > c.MaxX || wz < c.MinZ || wz > c.MaxZ) continue;
            float dx = wx - c.X;
            float dz = wz - c.Z;
            float d = dx * dx + dz * dz;
            if (d < best) { best = d; hit = i; }
        }
        return hit;
    }

    void Fit(Rect view)
    {
        if (_cells.Length == 0) return;
        if (_fitted && _fitW == view.Width && _fitH == view.Height) return;
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var c in _cells)
        {
            if (c.MinX < minX) minX = c.MinX;
            if (c.MinZ < minZ) minZ = c.MinZ;
            if (c.MaxX > maxX) maxX = c.MaxX;
            if (c.MaxZ > maxZ) maxZ = c.MaxZ;
        }
        bool had = _fitted && _scale > 0;
        double oldOx = _ox, oldOy = _oy, oldScale = _scale;
        double prevMinX = _minX, prevMinZ = _minZ, prevSpanZ = _spanZ;
        _minX = minX;
        _minZ = minZ;
        _spanX = Math.Max(1, maxX - minX);
        _spanZ = Math.Max(1, maxZ - minZ);
        const double pad = 16;
        double aw = Math.Max(1, view.Width - pad * 2);
        double ah = Math.Max(1, view.Height - pad * 2);
        _baseScale = Math.Min(aw / _spanX, ah / _spanZ);
        if (!had || _zoom <= 1.001)
        {
            _zoom = 1;
            _scale = _baseScale;
            double mapW = _spanX * _scale;
            double mapH = _spanZ * _scale;
            _ox = (view.Width - mapW) * 0.5;
            _oy = (view.Height - mapH) * 0.5;
        }
        else
        {
            double fx = prevMinX + (_fitW * 0.5 - oldOx) / oldScale;
            double fz = prevMinZ + prevSpanZ - (_fitH * 0.5 - oldOy) / oldScale;
            _scale = _baseScale * _zoom;
            _ox = view.Width * 0.5 - (fx - _minX) * _scale;
            _oy = view.Height * 0.5 - (_minZ + _spanZ - fz) * _scale;
            ClampPan(view.Width, view.Height);
        }
        _fitW = view.Width;
        _fitH = view.Height;
        _fitted = true;
    }

    void ClampPan(double viewW, double viewH)
    {
        const double margin = 48;
        double mapW = _spanX * _scale;
        double mapH = _spanZ * _scale;
        double minOx = margin - mapW;
        double maxOx = viewW - margin;
        _ox = minOx > maxOx ? (viewW - mapW) * 0.5 : Math.Clamp(_ox, minOx, maxOx);
        double minOy = margin - mapH;
        double maxOy = viewH - margin;
        _oy = minOy > maxOy ? (viewH - mapH) * 0.5 : Math.Clamp(_oy, minOy, maxOy);
    }

    Rect WorldRect(float x0, float z0, float x1, float z1)
    {
        double sx0 = _ox + (x0 - _minX) * _scale;
        double sx1 = _ox + (x1 - _minX) * _scale;
        double sy0 = _oy + (_minZ + _spanZ - z1) * _scale;
        double sy1 = _oy + (_minZ + _spanZ - z0) * _scale;
        return new Rect(new Point(sx0, sy0), new Point(sx1, sy1));
    }

    bool ScreenToWorld(Point p, out float x, out float z)
    {
        x = z = 0;
        if (_scale <= 0) return false;
        x = (float)(_minX + (p.X - _ox) / _scale);
        z = (float)(_minZ + _spanZ - (p.Y - _oy) / _scale);
        return true;
    }

    void DrawHint(DrawingContext dc, Rect view, string text)
    {
        var ft = MakeText(text, 12, HintBrush);
        dc.DrawText(ft, new Point(Math.Max(8, (view.Width - ft.Width) * 0.5), Math.Max(8, (view.Height - ft.Height) * 0.5)));
    }

    FormattedText MakeText(string text, double size, Brush brush)
    {
        double dpi = 1;
        try { dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; } catch { dpi = 1; }
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, HintFace, size, brush, dpi);
    }

    static T Freeze<T>(T freezable) where T : Freezable { freezable.Freeze(); return freezable; }

    static Pen FreezePen(Color color, double thickness, DashStyle? dash = null)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, thickness) { DashStyle = dash };
        pen.Freeze();
        return pen;
    }
}
