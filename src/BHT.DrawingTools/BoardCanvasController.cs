using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.InkEngine;

namespace BHT.DrawingTools;

public sealed class BoardCanvasController
{
    private readonly WhiteboardInkSurface _surface;
    public SelectionManager Selection { get; } = new();
    public VirtualInstrumentState Instrument { get; } = new();

    public ShapeKind? ActiveShapeKind { get; set; } = null;
    public bool Is3DFreeRotateMode { get; set; }
    public string ActiveFillColorHex { get; set; } = "#00000000";

    private enum PointerAction { None, DrawShape, MoveSelection, ResizeSelection, Rotate3D, MarqueeSelect, DragInstrument }
    private PointerAction _action;
    private Point _startWorld;
    private Point _lastWorld;
    private Point _pointerDownScreen;
    private int _resizeHandleIndex = -1; // 0:TL, 1:TR, 2:BR, 3:BL, 4:T, 5:R, 6:B, 7:L
    private ShapeElement? _previewShape;
    private WorldRect _marqueeRect = WorldRect.Empty;

    public event EventHandler? SelectionChanged;
    public event EventHandler<BoardElement>? ShapeCommitted;
    /// <summary>Optional intercept hook in world coordinates; returning true swallows pointer down (e.g. direct graph point plotting).</summary>
    public Func<Point, bool>? InterceptWorldClickHook { get; set; }

    public BoardCanvasController(WhiteboardInkSurface surface)
    {
        _surface = surface;
        _surface.PointerDownHook = OnPointerDown;
        _surface.PointerMoveHook = OnPointerMove;
        _surface.PointerUpHook = OnPointerUp;
        _surface.PenPointSnapper = (wx, wy) => Instrument.SnapToStraightEdgeIfClose(wx, wy);

        _surface.CustomUnderlayRenderer = RenderElements;
        _surface.CustomOverlayRenderer = RenderOverlay;
    }

    private void OnPointerDown(Point screenPt, bool isStylus)
    {
        _surface.Transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
        var worldPt = new Point(wx, wy);
        _startWorld = worldPt;
        _lastWorld = worldPt;
        _pointerDownScreen = screenPt;

        if (InterceptWorldClickHook?.Invoke(worldPt) == true)
        {
            _action = PointerAction.None;
            return;
        }

        if (Instrument.IsVisible && Instrument.TryPointerDown(wx, wy))
        {
            _action = PointerAction.DragInstrument;
            _surface.RefreshOverlay();
            return;
        }

        if (_surface.CurrentTool == ActiveTool.Shape)
        {
            // Allow interacting with already-selected object handles or moving it without leaving Shape tool
            if (Selection.HasSelection)
            {
                var bounds = Selection.GetSelectionBounds(_surface.Page);
                if (Selection.SelectedElementIds.Count == 1 &&
                    _surface.Page.Elements.FirstOrDefault(e => Selection.SelectedElementIds.Contains(e.Id)) is Solid3DElement)
                {
                    double orbitX = bounds.X + bounds.Width * 0.5;
                    double orbitY = bounds.Y - 28.0 / _surface.Transform.Zoom;
                    double orbTol = 20.0 / _surface.Transform.Zoom;
                    if ((Math.Abs(wx - orbitX) <= orbTol && Math.Abs(wy - orbitY) <= orbTol) ||
                        ((Is3DFreeRotateMode || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) && bounds.Contains(wx, wy)))
                    {
                        _action = PointerAction.Rotate3D;
                        return;
                    }
                }

                int handle = HitTestResizeHandle(bounds, wx, wy, 12.0 / _surface.Transform.Zoom);
                if (handle >= 0)
                {
                    _action = PointerAction.ResizeSelection;
                    _resizeHandleIndex = handle;
                    return;
                }

                if (bounds.Contains(wx, wy))
                {
                    _action = PointerAction.MoveSelection;
                    return;
                }
            }

            // Clicking an already-existing shape/graph/diagram in the workspace selects it instead of drawing on top
            bool additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if (TrySelectExistingInShapeMode(wx, wy, additive))
                return;

            if (Selection.HasSelection)
            {
                Selection.Clear();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }

            // When no shape tool is selected yet (default), behave as Select marquee on empty canvas
            if (!ActiveShapeKind.HasValue)
            {
                _action = PointerAction.MarqueeSelect;
                _marqueeRect = new WorldRect(wx, wy, 0, 0);
                _surface.RefreshOverlay();
                return;
            }

            _action = PointerAction.DrawShape;
            _previewShape = ShapeRenderer.CreateFromDrag(
                ActiveShapeKind.Value, worldPt, worldPt,
                _surface.CurrentColorHex, ActiveFillColorHex, _surface.CurrentThickness,
                Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            _surface.RefreshOverlay();
            return;
        }

        if (_surface.CurrentTool == ActiveTool.Select)
        {
            // Check 3D Orbit handle and 8 resize handles first
            if (Selection.HasSelection)
            {
                var bounds = Selection.GetSelectionBounds(_surface.Page);
                if (Selection.SelectedElementIds.Count == 1 &&
                    _surface.Page.Elements.FirstOrDefault(e => Selection.SelectedElementIds.Contains(e.Id)) is Solid3DElement)
                {
                    double orbitX = bounds.X + bounds.Width * 0.5;
                    double orbitY = bounds.Y - 28.0 / _surface.Transform.Zoom;
                    double orbTol = 20.0 / _surface.Transform.Zoom;
                    if ((Math.Abs(wx - orbitX) <= orbTol && Math.Abs(wy - orbitY) <= orbTol) ||
                        ((Is3DFreeRotateMode || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) && bounds.Contains(wx, wy)))
                    {
                        _action = PointerAction.Rotate3D;
                        return;
                    }
                }

                int handle = HitTestResizeHandle(bounds, wx, wy, 12.0 / _surface.Transform.Zoom);
                if (handle >= 0)
                {
                    _action = PointerAction.ResizeSelection;
                    _resizeHandleIndex = handle;
                    return;
                }

                if (bounds.Contains(wx, wy))
                {
                    _action = PointerAction.MoveSelection;
                    return;
                }
            }

            bool additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if (Selection.HitTestAndSelect(_surface.Page, wx, wy, additive))
            {
                _action = PointerAction.MoveSelection;
                _surface.RefreshOverlay();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                _action = PointerAction.MarqueeSelect;
                _marqueeRect = new WorldRect(wx, wy, 0, 0);
                _surface.RefreshOverlay();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void OnPointerMove(Point screenPt)
    {
        _surface.Transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
        var worldPt = new Point(wx, wy);

        switch (_action)
        {
            case PointerAction.DragInstrument:
                Instrument.TryPointerMove(wx, wy);
                _surface.RefreshOverlay();
                break;

            case PointerAction.DrawShape:
                if (ActiveShapeKind.HasValue)
                {
                    _previewShape = ShapeRenderer.CreateFromDrag(
                        ActiveShapeKind.Value, _startWorld, worldPt,
                        _surface.CurrentColorHex, ActiveFillColorHex, _surface.CurrentThickness,
                        Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                    _surface.RefreshOverlay();
                }
                break;

            case PointerAction.MoveSelection:
            {
                double dx = wx - _lastWorld.X;
                double dy = wy - _lastWorld.Y;
                Selection.TranslateSelection(_surface.Page, dx, dy);
                _lastWorld = worldPt;
                _surface.RedrawAll();
                break;
            }

            case PointerAction.Rotate3D:
            {
                if (_surface.Page.Elements.FirstOrDefault(e => Selection.SelectedElementIds.Contains(e.Id)) is Solid3DElement s3d)
                {
                    double dx = wx - _lastWorld.X;
                    double dy = wy - _lastWorld.Y;
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                    {
                        s3d.RollDegrees = NormalizeAngle(s3d.RollDegrees + dx * 0.65);
                    }
                    else
                    {
                        s3d.YawDegrees = NormalizeAngle(s3d.YawDegrees + dx * 0.65);
                        s3d.PitchDegrees = NormalizeAngle(s3d.PitchDegrees + dy * 0.55);
                    }
                    _lastWorld = worldPt;
                    _surface.RedrawAll();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
                break;
            }

            case PointerAction.ResizeSelection:
            {
                var b = Selection.GetSelectionBounds(_surface.Page);
                if (!b.IsEmpty)
                {
                    double oldW = Math.Max(8, b.Width);
                    double oldH = Math.Max(8, b.Height);
                    double anchorX = b.X;
                    double anchorY = b.Y;
                    double sx = 1.0, sy = 1.0;

                    if (_resizeHandleIndex is 0 or 3 or 7) // Left edge moves
                    {
                        anchorX = b.Right;
                        sx = Math.Max(12, b.Right - wx) / oldW;
                    }
                    else if (_resizeHandleIndex is 1 or 2 or 5) // Right edge moves
                    {
                        anchorX = b.X;
                        sx = Math.Max(12, wx - b.X) / oldW;
                    }

                    if (_resizeHandleIndex is 0 or 1 or 4) // Top edge moves
                    {
                        anchorY = b.Bottom;
                        sy = Math.Max(12, b.Bottom - wy) / oldH;
                    }
                    else if (_resizeHandleIndex is 2 or 3 or 6) // Bottom edge moves
                    {
                        anchorY = b.Y;
                        sy = Math.Max(12, wy - b.Y) / oldH;
                    }

                    Selection.ScaleSelection(_surface.Page, anchorX, anchorY, sx, sy);
                    _surface.RedrawAll();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
                break;
            }

            case PointerAction.MarqueeSelect:
                _marqueeRect = new WorldRect(
                    Math.Min(_startWorld.X, wx),
                    Math.Min(_startWorld.Y, wy),
                    Math.Abs(wx - _startWorld.X),
                    Math.Abs(wy - _startWorld.Y));
                _surface.RefreshOverlay();
                break;
        }
    }

    private void OnPointerUp(Point screenPt)
    {
        if (_action == PointerAction.DragInstrument)
        {
            Instrument.PointerUp();
        }
        else if (_action == PointerAction.DrawShape && _previewShape != null)
        {
            double dragScreenDist = Math.Sqrt(
                Math.Pow(screenPt.X - _pointerDownScreen.X, 2) +
                Math.Pow(screenPt.Y - _pointerDownScreen.Y, 2));

            if (dragScreenDist < 8.0)
            {
                // Click (not drag) after drawing -> select clicked shape WITHOUT forcing top menu back to Select tool
                _surface.Transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
                bool additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
                Selection.HitTestAndSelect(_surface.Page, wx, wy, additive);
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
            else if (_previewShape.Width >= 8 || _previewShape.Height >= 8)
            {
                var committed = _previewShape;
                _surface.UndoRedo.ExecuteCommand(new BHT.Core.UndoRedo.AddElementCommand(_surface.Page, committed, "Vẽ hình học"));
                _surface.RefreshElements();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
                ShapeCommitted?.Invoke(this, committed);
            }
            _previewShape = null;
        }
        else if (_action == PointerAction.MarqueeSelect)
        {
            if (_marqueeRect.Width > 4 || _marqueeRect.Height > 4)
            {
                Selection.SelectInRect(_surface.Page, _marqueeRect, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
            _marqueeRect = WorldRect.Empty;
        }
        else if (_action == PointerAction.MoveSelection || _action == PointerAction.ResizeSelection || _action == PointerAction.Rotate3D)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        _action = PointerAction.None;
        _surface.RefreshOverlay();
    }

    public bool TrySelectExistingInShapeMode(double wx, double wy, bool additive = false)
    {
        if (!Selection.HitTestAndSelect(_surface.Page, wx, wy, additive))
            return false;
        _action = PointerAction.MoveSelection;
        _surface.RefreshOverlay();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static double NormalizeAngle(double deg)
    {
        while (deg > 180) deg -= 360;
        while (deg < -180) deg += 360;
        return deg;
    }

    private static int HitTestResizeHandle(WorldRect b, double wx, double wy, double tol)
    {
        if (b.IsEmpty) return -1;
        double cx = b.X + b.Width * 0.5;
        double cy = b.Y + b.Height * 0.5;
        Point[] handles =
        {
            new(b.X, b.Y),
            new(b.Right, b.Y),
            new(b.Right, b.Bottom),
            new(b.X, b.Bottom),
            new(cx, b.Y),
            new(b.Right, cy),
            new(cx, b.Bottom),
            new(b.X, cy)
        };
        for (int i = 0; i < handles.Length; i++)
        {
            if (Math.Abs(wx - handles[i].X) <= tol && Math.Abs(wy - handles[i].Y) <= tol)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// Additional external underlay renderer for Images/PDFs/Text/Math added in Phase 3.
    /// </summary>
    public Action<DrawingContext, BoardElement>? ElementExtraRenderer { get; set; }

    /// <summary>
    /// Additional external overlay renderer (e.g., AI Beautifier Preview in Phase 4).
    /// </summary>
    public Action<DrawingContext, InfiniteCanvasTransform>? ExtraOverlayRenderer { get; set; }

    private void RenderElements(DrawingContext dc, InfiniteCanvasTransform transform, int revealStep)
    {
        foreach (var el in _surface.Page.Elements)
        {
            if (el.RevealOrder > revealStep) continue;
            if (el is ShapeElement sh)
            {
                ShapeRenderer.RenderShape(dc, sh);
            }
            else if (el is Solid3DElement s3d)
            {
                Solid3DRenderer.RenderSolid(dc, s3d);
            }
            else
            {
                ElementExtraRenderer?.Invoke(dc, el);
            }
        }
    }

    private void RenderOverlay(DrawingContext dc, InfiniteCanvasTransform transform)
    {
        if (_previewShape != null)
        {
            ShapeRenderer.RenderShape(dc, _previewShape);
            // Live angle & length / radius readout badge while drawing straight lines, arrows, or circles
            string? badge = null;
            Point anchor = new(_previewShape.Bounds.Right + 10 / transform.Zoom, _previewShape.Bounds.Y - 22 / transform.Zoom);
            if (_previewShape.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow && _previewShape.ControlPoints.Count >= 2)
            {
                var p1 = _previewShape.ControlPoints[0];
                var p2 = _previewShape.ControlPoints[1];
                double dx = p2.X - p1.X, dy = -(p2.Y - p1.Y);
                double len = Math.Sqrt(dx * dx + dy * dy);
                double deg = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                if (deg < 0) deg += 360;
                badge = $"L = {len:0} px  |  ∠ = {deg:0}°";
                anchor = new Point(p2.X + 12 / transform.Zoom, p2.Y - 24 / transform.Zoom);
            }
            else if (_previewShape.ShapeKind == ShapeKind.Circle)
            {
                badge = $"R = {_previewShape.Width * 0.5:0} px";
            }
            if (badge != null)
            {
                double fs = 12.5 / transform.Zoom;
                var ft = new FormattedText(badge, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), fs, Brushes.White, 1.0);
                var pad = 5.0 / transform.Zoom;
                var rect = new Rect(anchor.X, anchor.Y, ft.Width + pad * 2, ft.Height + pad);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)), null, rect, 5 / transform.Zoom, 5 / transform.Zoom);
                dc.DrawText(ft, new Point(anchor.X + pad, anchor.Y + pad * 0.5));
            }
        }

        if (!_marqueeRect.IsEmpty)
        {
            var pen = new Pen(Brushes.DodgerBlue, 1.5 / transform.Zoom) { DashStyle = DashStyles.Dash };
            pen.Freeze();
            var fill = new SolidColorBrush(Color.FromArgb(24, 59, 130, 246));
            fill.Freeze();
            dc.DrawRectangle(fill, pen, new Rect(_marqueeRect.X, _marqueeRect.Y, _marqueeRect.Width, _marqueeRect.Height));
        }

        if (_surface.CurrentTool == ActiveTool.Select && Selection.HasSelection)
            Selection.RenderSelectionOverlay(dc, _surface.Page, transform.Zoom);

        Instrument.Render(dc);
        ExtraOverlayRenderer?.Invoke(dc, transform);
    }
}
