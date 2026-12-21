using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.Core.UndoRedo;

namespace BHT.InkEngine;

public sealed class WhiteboardInkSurface : FrameworkElement
{
    private readonly VisualCollection _visuals;
    private readonly DrawingVisual _backgroundVisual = new();
    private readonly DrawingVisual _underlayElementsVisual = new();
    private readonly DrawingVisual _bakedStrokesVisual = new();
    private readonly DrawingVisual _liveStrokeVisual = new();
    private readonly DrawingVisual _overlayVisual = new();

    private readonly BhtStylusPlugIn _stylusPlugIn = new();
    private readonly LaserTrailManager _laserManager = new();
    private readonly DispatcherTimer _laserTimer;

    private BoardPage _page = new();
    private UndoRedoManager _undoRedo = new();
    private readonly InfiniteCanvasTransform _transform = new();

    // Active stroke state
    private StrokeData? _activeStroke;
    private bool _isDrawingMouse;
    private bool _isDrawingStylus;
    private bool _isPanning;
    private Point _lastPanScreenPos;
    private bool _isErasing;
    private Point _lastEraserScreenPos;
    private bool _hasMouseHover;
    private Point _mouseHoverScreenPos;

    // Lasso / Beautify / Selection state
    private readonly List<InkPoint> _activeLassoPoints = new();
    private bool _isDrawingLasso;

    // Multi-touch manipulation tracking
    private bool _isManipulating;

    // Live remote strokes streamed from a wireless tablet companion
    private readonly Dictionary<Guid, StrokeData> _remoteLiveStrokes = new();

    // External rendering & snap hooks (e.g., Shapes, PDF/Images, Geometry Tools, Selection Boxes, AI Preview)
    public Action<DrawingContext, InfiniteCanvasTransform, int>? CustomUnderlayRenderer { get; set; }
    public Action<DrawingContext, InfiniteCanvasTransform>? CustomOverlayRenderer { get; set; }
    public Func<double, double, Point>? PenPointSnapper { get; set; }

    // External pointer hooks for non-ink tools (Select, Shape, Text, Geometry Instruments)
    public Action<Point, bool>? PointerDownHook { get; set; }
    public Action<Point>? PointerMoveHook { get; set; }
    public Action<Point>? PointerUpHook { get; set; }

    // Current tool configuration
    public ActiveTool CurrentTool { get; set; } = ActiveTool.Pen;
    public PenType CurrentPenType { get; set; } = PenType.Regular;
    public string CurrentColorHex { get; set; } = "#FF111827";
    public double CurrentThickness { get; set; } = 3.5;
    public double CurrentOpacity { get; set; } = 1.0;
    public bool UsePressure { get; set; } = true;
    public bool UseTilt { get; set; } = true;
    public EraserMode CurrentEraserMode { get; set; } = EraserMode.PartialPoint;
    public double EraserRadius { get; set; } = 16.0;
    public bool PalmRejectionEnabled { get; set; } = true;
    public bool TouchDrawingEnabled { get; set; } = true;
    public int PresentationRevealStep { get; set; } = int.MaxValue;

    public InfiniteCanvasTransform Transform => _transform;
    public BoardPage Page => _page;
    public UndoRedoManager UndoRedo => _undoRedo;

    public event EventHandler? ViewportChanged;
    public event EventHandler<StrokeData>? StrokeCommitted;
    public event EventHandler<IReadOnlyList<InkPoint>>? LassoCompleted;
    public event EventHandler? BoardContentModified;
    public event EventHandler? SurfaceVisualUpdated;

    public WhiteboardInkSurface()
    {
        Focusable = true;
        ClipToBounds = true;
        IsManipulationEnabled = true;

        _visuals = new VisualCollection(this)
        {
            _backgroundVisual,
            _underlayElementsVisual,
            _bakedStrokesVisual,
            _liveStrokeVisual,
            _overlayVisual
        };

        // Attach Real-Time Stylus plug-in on the hardware stylus thread
        StylusPlugIns.Add(_stylusPlugIn);
        _stylusPlugIn.PacketDown += OnStylusPacketDown;
        _stylusPlugIn.PacketMove += OnStylusPacketMove;
        _stylusPlugIn.PacketUp += OnStylusPacketUp;

        _laserTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _laserTimer.Tick += (_, _) =>
        {
            bool keepAlive = _laserManager.PruneExpired();
            RenderOverlay();
            if (!keepAlive)
            {
                _laserTimer.Stop();
                SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
            }
        };

        SizeChanged += (_, _) => RedrawAll();
    }

    protected override int VisualChildrenCount => _visuals.Count;
    protected override Visual GetVisualChild(int index) => _visuals[index];

    // Hit-test background so mouse/stylus events always arrive everywhere on canvas
    protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters)
        => new PointHitTestResult(this, hitTestParameters.HitPoint);

    public void BindPage(BoardPage page, UndoRedoManager undoRedo)
    {
        _page = page;
        _undoRedo = undoRedo;
        _transform.LoadFromPage(page);
        _activeStroke = null;
        _activeLassoPoints.Clear();
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RedrawAll()
    {
        RenderBackground();
        RenderUnderlayElements();
        RenderBakedStrokes();
        RenderLiveStroke();
        RenderOverlay();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshElements()
    {
        RenderUnderlayElements();
        RenderOverlay();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshBakedStrokes()
    {
        RenderBakedStrokes();
        RenderOverlay();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshOverlay()
    {
        RenderOverlay();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void ZoomBy(double factor, Point? screenAnchor = null)
    {
        var anchor = screenAnchor ?? new Point(ActualWidth * 0.5, ActualHeight * 0.5);
        _transform.ZoomAtScreenPoint(factor, anchor.X, anchor.Y);
        _transform.SaveToPage(_page);
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetZoom(double targetZoom)
    {
        _transform.SetZoomAtCenter(targetZoom, ActualWidth, ActualHeight);
        _transform.SaveToPage(_page);
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ResetView()
    {
        _transform.PanX = 0;
        _transform.PanY = 0;
        _transform.Zoom = 1.0;
        _transform.SaveToPage(_page);
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    public void FitContentToView()
    {
        WorldRect union = WorldRect.Empty;
        foreach (var s in _page.Strokes)
            union = WorldRect.Union(union, s.Bounds);
        foreach (var e in _page.Elements)
            union = WorldRect.Union(union, e.Bounds);

        if (union.IsEmpty || ActualWidth <= 40 || ActualHeight <= 40)
        {
            ResetView();
            return;
        }

        double pad = 60;
        double scaleX = (ActualWidth - pad * 2) / Math.Max(10, union.Width);
        double scaleY = (ActualHeight - pad * 2) / Math.Max(10, union.Height);
        double newZoom = Math.Clamp(Math.Min(scaleX, scaleY), InfiniteCanvasTransform.MinZoom, 2.0);
        _transform.Zoom = newZoom;
        _transform.PanX = ActualWidth * 0.5 - union.CenterX * newZoom;
        _transform.PanY = ActualHeight * 0.5 - union.CenterY * newZoom;
        _transform.SaveToPage(_page);
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    #region Real-Time Stylus Thread Handlers

    private void OnStylusPacketDown(RawStylusPacket pkt)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            Focus();
            var screenPt = new Point(pkt.ScreenX, pkt.ScreenY);

            // Inverted stylus tip or barrel button switches seamlessly to eraser
            if (pkt.IsInverted)
            {
                _isDrawingStylus = true;
                BeginEraseAt(screenPt);
                return;
            }

            if (CurrentTool == ActiveTool.Pen)
            {
                _isDrawingStylus = true;
                BeginInkStroke(screenPt, pkt.Pressure, pkt.TiltX, pkt.TiltY, pkt.TimestampMs);
            }
            else if (CurrentTool == ActiveTool.Eraser)
            {
                _isDrawingStylus = true;
                BeginEraseAt(screenPt);
            }
            else if (CurrentTool == ActiveTool.BeautifyLasso)
            {
                _isDrawingStylus = true;
                BeginLassoAt(screenPt);
            }
            else if (CurrentTool == ActiveTool.HandPan)
            {
                _isPanning = true;
                _lastPanScreenPos = screenPt;
            }
            else
            {
                PointerDownHook?.Invoke(screenPt, true);
            }
        });
    }

    private void OnStylusPacketMove(RawStylusPacket pkt)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            var screenPt = new Point(pkt.ScreenX, pkt.ScreenY);
            if (pkt.IsInverted || (_isErasing && _isDrawingStylus))
            {
                ContinueEraseAt(screenPt);
                return;
            }

            if (_isDrawingStylus && CurrentTool == ActiveTool.Pen)
            {
                ContinueInkStroke(screenPt, pkt.Pressure, pkt.TiltX, pkt.TiltY, pkt.TimestampMs);
            }
            else if (_isDrawingStylus && CurrentTool == ActiveTool.BeautifyLasso)
            {
                ContinueLassoAt(screenPt);
            }
            else if (_isPanning)
            {
                PanTo(screenPt);
            }
            else
            {
                PointerMoveHook?.Invoke(screenPt);
            }
        });
    }

    private void OnStylusPacketUp(RawStylusPacket pkt)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        {
            var screenPt = new Point(pkt.ScreenX, pkt.ScreenY);
            if (_isErasing)
            {
                EndErase();
            }
            else if (_isDrawingStylus && CurrentTool == ActiveTool.Pen)
            {
                EndInkStroke();
            }
            else if (_isDrawingStylus && CurrentTool == ActiveTool.BeautifyLasso)
            {
                EndLasso();
            }
            else if (_isPanning)
            {
                _isPanning = false;
            }
            else
            {
                PointerUpHook?.Invoke(screenPt);
            }
            _isDrawingStylus = false;
        });
    }

    #endregion

    #region Mouse & Touch Input (with Palm Rejection + Multi-Touch Pan/Zoom)

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        // Ignore synthesized mouse events caused by stylus or touch when stylus is active
        if (e.StylusDevice != null) return;
        if (PalmRejectionEnabled && _stylusPlugIn.IsStylusRecentlyActive) return;

        Focus();
        CaptureMouse();
        var screenPt = e.GetPosition(this);

        if (Keyboard.IsKeyDown(Key.Space) || CurrentTool == ActiveTool.HandPan)
        {
            _isPanning = true;
            _lastPanScreenPos = screenPt;
            return;
        }

        if (CurrentTool == ActiveTool.Pen)
        {
            _isDrawingMouse = true;
            double ts = DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerMillisecond;
            BeginInkStroke(screenPt, 0.55f, 0f, 0f, ts);
        }
        else if (CurrentTool == ActiveTool.Eraser)
        {
            _isDrawingMouse = true;
            BeginEraseAt(screenPt);
        }
        else if (CurrentTool == ActiveTool.BeautifyLasso)
        {
            _isDrawingMouse = true;
            BeginLassoAt(screenPt);
        }
        else
        {
            PointerDownHook?.Invoke(screenPt, false);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.StylusDevice != null) return;

        var screenPt = e.GetPosition(this);
        _hasMouseHover = true;
        _mouseHoverScreenPos = screenPt;

        if (_isPanning)
        {
            PanTo(screenPt);
            return;
        }

        if (_isDrawingMouse && CurrentTool == ActiveTool.Pen)
        {
            double ts = DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerMillisecond;
            ContinueInkStroke(screenPt, 0.55f, 0f, 0f, ts);
        }
        else if (_isDrawingMouse && CurrentTool == ActiveTool.Eraser)
        {
            ContinueEraseAt(screenPt);
        }
        else if (_isDrawingMouse && CurrentTool == ActiveTool.BeautifyLasso)
        {
            ContinueLassoAt(screenPt);
        }
        else if (CurrentTool == ActiveTool.Eraser)
        {
            RenderOverlay();
        }
        else
        {
            PointerMoveHook?.Invoke(screenPt);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (e.StylusDevice != null) return;

        if (IsMouseCaptured) ReleaseMouseCapture();
        var screenPt = e.GetPosition(this);

        if (_isPanning)
        {
            _isPanning = false;
            return;
        }

        if (_isErasing)
        {
            EndErase();
        }
        else if (_isDrawingMouse && CurrentTool == ActiveTool.Pen)
        {
            EndInkStroke();
        }
        else if (_isDrawingMouse && CurrentTool == ActiveTool.BeautifyLasso)
        {
            EndLasso();
        }
        else
        {
            PointerUpHook?.Invoke(screenPt);
        }
        _isDrawingMouse = false;
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (e.StylusDevice != null) return;
        Focus();
        CaptureMouse();
        _isPanning = true;
        _lastPanScreenPos = e.GetPosition(this);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (_isPanning)
        {
            _isPanning = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hasMouseHover = false;
        if (CurrentTool == ActiveTool.Eraser) RenderOverlay();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        var pos = e.GetPosition(this);
        if (Keyboard.Modifiers == ModifierKeys.Shift)
        {
            _transform.PanByScreenDelta(e.Delta * 0.4, 0);
            _transform.SaveToPage(_page);
            RedrawAll();
            ViewportChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            double factor = e.Delta > 0 ? 1.12 : (1.0 / 1.12);
            ZoomBy(factor, pos);
        }
    }

    protected override void OnManipulationStarting(ManipulationStartingEventArgs e)
    {
        base.OnManipulationStarting(e);
        // Palm rejection: if stylus is touching or very recently active, suppress touch manipulation
        if (PalmRejectionEnabled && (_stylusPlugIn.IsStylusCurrentlyDown || _stylusPlugIn.IsStylusRecentlyActive))
        {
            e.Cancel();
            return;
        }
        e.ManipulationContainer = this;
        e.Mode = ManipulationModes.Scale | ManipulationModes.Translate;
        _isManipulating = true;
    }

    protected override void OnManipulationDelta(ManipulationDeltaEventArgs e)
    {
        base.OnManipulationDelta(e);
        if (!_isManipulating) return;

        var delta = e.DeltaManipulation;
        if (Math.Abs(delta.Scale.X - 1.0) > 0.001)
        {
            _transform.ZoomAtScreenPoint(delta.Scale.X, e.ManipulationOrigin.X, e.ManipulationOrigin.Y);
        }
        if (Math.Abs(delta.Translation.X) > 0.1 || Math.Abs(delta.Translation.Y) > 0.1)
        {
            _transform.PanByScreenDelta(delta.Translation.X, delta.Translation.Y);
        }
        _transform.SaveToPage(_page);
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnManipulationCompleted(ManipulationCompletedEventArgs e)
    {
        base.OnManipulationCompleted(e);
        _isManipulating = false;
    }

    #endregion

    #region Ink, Eraser & Lasso Actions

    private void BeginInkStroke(Point screenPt, float pressure, float tiltX, float tiltY, double ts)
    {
        _transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
        if (PenPointSnapper != null && CurrentPenType != PenType.LaserPointer)
        {
            var snapped = PenPointSnapper(wx, wy);
            wx = snapped.X;
            wy = snapped.Y;
        }
        var pt = new InkPoint(wx, wy, pressure, tiltX, tiltY, ts);

        if (CurrentPenType == PenType.LaserPointer)
        {
            _laserManager.BeginTrail(pt, CurrentColorHex, CurrentThickness);
            if (!_laserTimer.IsEnabled) _laserTimer.Start();
            RenderOverlay();
            SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }

        _activeStroke = new StrokeData
        {
            PenType = CurrentPenType,
            ColorHex = CurrentColorHex,
            Thickness = CurrentThickness,
            Opacity = CurrentOpacity,
            UsePressure = UsePressure,
            UseTilt = UseTilt
        };
        _activeStroke.Points.Add(pt);
        RenderLiveStroke();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void ContinueInkStroke(Point screenPt, float pressure, float tiltX, float tiltY, double ts)
    {
        _transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
        if (PenPointSnapper != null && CurrentPenType != PenType.LaserPointer)
        {
            var snapped = PenPointSnapper(wx, wy);
            wx = snapped.X;
            wy = snapped.Y;
        }
        var pt = new InkPoint(wx, wy, pressure, tiltX, tiltY, ts);

        if (CurrentPenType == PenType.LaserPointer)
        {
            _laserManager.AddPoint(pt);
            RenderOverlay();
            SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (_activeStroke == null) return;
        // Minimum spacing filter (~0.8 world units) prevents redundant micro-jitter points
        if (_activeStroke.Points.Count == 0 || _activeStroke.Points[^1].DistanceTo(pt) >= 0.8)
        {
            _activeStroke.Points.Add(pt);
            RenderLiveStroke();
            SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
        }
    }

    private void EndInkStroke()
    {
        if (CurrentPenType == PenType.LaserPointer)
        {
            _laserManager.EndTrail();
            return;
        }

        if (_activeStroke == null) return;
        var finished = _activeStroke;
        _activeStroke = null;
        RenderLiveStroke();

        if (finished.Points.Count == 0) return;

        _undoRedo.ExecuteCommand(new AddStrokeCommand(_page, finished));
        RenderBakedStrokes();
        StrokeCommitted?.Invoke(this, finished);
        BoardContentModified?.Invoke(this, EventArgs.Empty);
    }

    private void BeginEraseAt(Point screenPt)
    {
        _isErasing = true;
        _lastEraserScreenPos = screenPt;

        if (CurrentEraserMode == EraserMode.RegionLasso)
        {
            BeginLassoAt(screenPt);
            return;
        }

        if (CurrentEraserMode == EraserMode.ClearAll)
        {
            var clearRes = PartialEraserEngine.ClearAll(_page);
            if (clearRes.HasChanges)
            {
                _undoRedo.ExecuteCommand(new ReplaceStrokesCommand(_page, clearRes.Removed, clearRes.Added, "Tẩy toàn bộ trang"));
                RenderBakedStrokes();
                BoardContentModified?.Invoke(this, EventArgs.Empty);
            }
            _isErasing = false;
            return;
        }

        ApplyEraserAlong(screenPt, screenPt);
        RenderOverlay();
    }

    private void ContinueEraseAt(Point screenPt)
    {
        if (CurrentEraserMode == EraserMode.RegionLasso)
        {
            ContinueLassoAt(screenPt);
            return;
        }
        ApplyEraserAlong(_lastEraserScreenPos, screenPt);
        _lastEraserScreenPos = screenPt;
        _mouseHoverScreenPos = screenPt;
        _hasMouseHover = true;
        RenderOverlay();
    }

    private void EndErase()
    {
        if (CurrentEraserMode == EraserMode.RegionLasso)
        {
            var poly = _activeLassoPoints.ToList();
            _activeLassoPoints.Clear();
            _isDrawingLasso = false;
            if (poly.Count >= 3)
            {
                var res = PartialEraserEngine.EraseByLasso(_page, poly);
                if (res.HasChanges)
                {
                    _undoRedo.ExecuteCommand(new ReplaceStrokesCommand(_page, res.Removed, res.Added, "Tẩy theo vùng"));
                    RenderBakedStrokes();
                    BoardContentModified?.Invoke(this, EventArgs.Empty);
                }
            }
        }
        _isErasing = false;
        RenderOverlay();
    }

    private void ApplyEraserAlong(Point s1, Point s2)
    {
        double dist = Math.Sqrt((s2.X - s1.X) * (s2.X - s1.X) + (s2.Y - s1.Y) * (s2.Y - s1.Y));
        int steps = Math.Max(1, (int)Math.Ceiling(dist / Math.Max(4.0, EraserRadius * 0.4)));
        double worldRadius = EraserRadius / _transform.Zoom;

        bool changed = false;
        var allRemoved = new List<StrokeData>();
        var allAdded = new List<StrokeData>();

        // Snapshot working strokes via Undo/Redo command per drag step for responsiveness
        for (int i = 0; i <= steps; i++)
        {
            double t = steps == 0 ? 1.0 : (double)i / steps;
            double sx = s1.X + (s2.X - s1.X) * t;
            double sy = s1.Y + (s2.Y - s1.Y) * t;
            _transform.ScreenToWorld(sx, sy, out double wx, out double wy);

            var res = CurrentEraserMode == EraserMode.WholeStroke
                ? PartialEraserEngine.EraseWholeStrokes(_page, wx, wy, worldRadius)
                : PartialEraserEngine.ErasePartial(_page, wx, wy, worldRadius);

            if (res.HasChanges)
            {
                _undoRedo.ExecuteCommand(new ReplaceStrokesCommand(
                    _page, res.Removed, res.Added,
                    CurrentEraserMode == EraserMode.WholeStroke ? "Tẩy theo nét" : "Tẩy một phần"));
                changed = true;
            }
        }

        if (changed)
        {
            RenderBakedStrokes();
            BoardContentModified?.Invoke(this, EventArgs.Empty);
        }
    }

    private void BeginLassoAt(Point screenPt)
    {
        _isDrawingLasso = true;
        _activeLassoPoints.Clear();
        _transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
        _activeLassoPoints.Add(new InkPoint(wx, wy));
        RenderOverlay();
    }

    private void ContinueLassoAt(Point screenPt)
    {
        if (!_isDrawingLasso) return;
        _transform.ScreenToWorld(screenPt.X, screenPt.Y, out double wx, out double wy);
        var pt = new InkPoint(wx, wy);
        if (_activeLassoPoints.Count == 0 || _activeLassoPoints[^1].DistanceTo(pt) > 3.0)
        {
            _activeLassoPoints.Add(pt);
            RenderOverlay();
        }
    }

    private void EndLasso()
    {
        _isDrawingLasso = false;
        var pts = _activeLassoPoints.ToList();
        _activeLassoPoints.Clear();
        RenderOverlay();
        if (pts.Count >= 3)
            LassoCompleted?.Invoke(this, pts);
    }

    private void PanTo(Point screenPt)
    {
        double dx = screenPt.X - _lastPanScreenPos.X;
        double dy = screenPt.Y - _lastPanScreenPos.Y;
        _lastPanScreenPos = screenPt;
        _transform.PanByScreenDelta(dx, dy);
        _transform.SaveToPage(_page);
        RedrawAll();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Layered Visual Rendering

    private void RenderBackground()
    {
        using var dc = _backgroundVisual.RenderOpen();
        BoardBackgroundRenderer.RenderBackground(dc, _page, _transform, ActualWidth, ActualHeight);
    }

    private void RenderUnderlayElements()
    {
        using var dc = _underlayElementsVisual.RenderOpen();
        if (ActualWidth <= 0 || ActualHeight <= 0 || CustomUnderlayRenderer == null) return;

        var matrix = new Matrix(_transform.Zoom, 0, 0, _transform.Zoom, _transform.PanX, _transform.PanY);
        dc.PushTransform(new MatrixTransform(matrix));
        CustomUnderlayRenderer(dc, _transform, PresentationRevealStep);
        dc.Pop();
    }

    private void RenderBakedStrokes()
    {
        using var dc = _bakedStrokesVisual.RenderOpen();
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        var matrix = new Matrix(_transform.Zoom, 0, 0, _transform.Zoom, _transform.PanX, _transform.PanY);
        dc.PushTransform(new MatrixTransform(matrix));

        _transform.ScreenToWorld(-50, -50, out double vLeft, out double vTop);
        _transform.ScreenToWorld(ActualWidth + 50, ActualHeight + 50, out double vRight, out double vBottom);
        var viewWorldRect = new WorldRect(vLeft, vTop, vRight - vLeft, vBottom - vTop);

        foreach (var stroke in _page.Strokes)
        {
            if (stroke.RevealOrder > PresentationRevealStep) continue;
            if (!stroke.Bounds.Intersects(viewWorldRect)) continue;
            StrokeGeometryBuilder.DrawStroke(dc, stroke);
        }

        dc.Pop();
    }

    private void RenderLiveStroke()
    {
        using var dc = _liveStrokeVisual.RenderOpen();
        bool hasLocal = _activeStroke != null && _activeStroke.Points.Count > 0;
        bool hasRemote = _remoteLiveStrokes.Count > 0;
        if (!hasLocal && !hasRemote) return;

        var matrix = new Matrix(_transform.Zoom, 0, 0, _transform.Zoom, _transform.PanX, _transform.PanY);
        dc.PushTransform(new MatrixTransform(matrix));
        if (hasLocal)
            StrokeGeometryBuilder.DrawStroke(dc, _activeStroke!);
        foreach (var rs in _remoteLiveStrokes.Values)
        {
            if (rs.Points.Count > 0)
                StrokeGeometryBuilder.DrawStroke(dc, rs);
        }
        dc.Pop();
    }

    public WorldRect GetVisibleWorldBounds()
    {
        double w = ActualWidth > 10 ? ActualWidth : 1280;
        double h = ActualHeight > 10 ? ActualHeight : 720;
        _transform.ScreenToWorld(0, 0, out double left, out double top);
        _transform.ScreenToWorld(w, h, out double right, out double bottom);
        return new WorldRect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }

    public void BeginRemoteStroke(StrokeData stroke)
    {
        stroke.Points.RemoveAll(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y));
        if (stroke.Points.Count == 0) return;
        _remoteLiveStrokes[stroke.Id] = stroke;
        RenderLiveStroke();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void AppendRemoteStrokePoints(Guid strokeId, IReadOnlyList<InkPoint> points)
    {
        if (!_remoteLiveStrokes.TryGetValue(strokeId, out var stroke)) return;
        bool added = false;
        foreach (var pt in points)
        {
            if (!double.IsFinite(pt.X) || !double.IsFinite(pt.Y)) continue;
            // Reject corrupted digitizer/network jump spikes (> 500 world units in < 40 ms)
            if (stroke.Points.Count > 0)
            {
                var prev = stroke.Points[^1];
                double dist = prev.DistanceTo(pt);
                double dt = pt.TimestampMs - prev.TimestampMs;
                if (dist > 500.0 && dt >= 0 && dt < 45.0)
                    continue;
            }
            stroke.Points.Add(pt);
            added = true;
        }
        if (!added) return;
        RenderLiveStroke();
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void CancelRemoteStroke(Guid strokeId)
    {
        if (_remoteLiveStrokes.Remove(strokeId))
        {
            RenderLiveStroke();
            SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
        }
    }

    public void CommitRemoteStroke(Guid strokeId)
    {
        if (!_remoteLiveStrokes.Remove(strokeId, out var stroke)) return;
        if (stroke.Points.Count == 0)
        {
            RenderLiveStroke();
            return;
        }
        _undoRedo.ExecuteCommand(new AddStrokeCommand(_page, stroke));
        RenderBakedStrokes();
        RenderLiveStroke();
        StrokeCommitted?.Invoke(this, stroke);
        BoardContentModified?.Invoke(this, EventArgs.Empty);
        SurfaceVisualUpdated?.Invoke(this, EventArgs.Empty);
    }

    public bool EraseAtWorldPoint(double wx, double wy, double worldRadius, bool wholeStroke = false)
    {
        var res = wholeStroke
            ? PartialEraserEngine.EraseWholeStrokes(_page, wx, wy, worldRadius)
            : PartialEraserEngine.ErasePartial(_page, wx, wy, worldRadius);
        if (!res.HasChanges) return false;

        _undoRedo.ExecuteCommand(new ReplaceStrokesCommand(
            _page, res.Removed, res.Added, wholeStroke ? "Tẩy nét (Tablet)" : "Tẩy một phần (Tablet)"));
        RenderBakedStrokes();
        BoardContentModified?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public byte[] RenderSnapshotJpeg(out WorldRect visibleWorldBounds, int maxWidth = 1440, int quality = 82)
    {
        visibleWorldBounds = GetVisibleWorldBounds();
        int aw = Math.Max(64, (int)Math.Round(ActualWidth > 10 ? ActualWidth : 1280));
        int ah = Math.Max(64, (int)Math.Round(ActualHeight > 10 ? ActualHeight : 720));

        double scale = aw > maxWidth ? (double)maxWidth / aw : 1.0;
        int tw = Math.Max(64, (int)Math.Round(aw * scale));
        int th = Math.Max(64, (int)Math.Round(ah * scale));
        double dpi = 96.0 * scale;

        // Render the 5 layered DrawingVisuals directly at exact DPI instead of VisualBrush(this)
        // so the tablet always gets a pixel-identical mirror regardless of Windows DPI scaling.
        var baseVisual = new DrawingVisual();
        using (var dc = baseVisual.RenderOpen())
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, aw, ah));

        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(tw, th, dpi, dpi, PixelFormats.Pbgra32);
        rtb.Render(baseVisual);
        rtb.Render(_backgroundVisual);
        rtb.Render(_underlayElementsVisual);
        rtb.Render(_bakedStrokesVisual);
        rtb.Render(_liveStrokeVisual);
        rtb.Render(_overlayVisual);

        var encoder = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = Math.Clamp(quality, 45, 95) };
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var ms = new System.IO.MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    private void RenderOverlay()
    {
        using var dc = _overlayVisual.RenderOpen();

        var matrix = new Matrix(_transform.Zoom, 0, 0, _transform.Zoom, _transform.PanX, _transform.PanY);
        dc.PushTransform(new MatrixTransform(matrix));

        if (_laserManager.HasActiveTrails)
            _laserManager.Render(dc);

        if (_activeLassoPoints.Count >= 2)
        {
            var lassoPen = new Pen(new SolidColorBrush(Color.FromRgb(37, 99, 235)), 2.0 / _transform.Zoom)
            {
                DashStyle = DashStyles.Dash
            };
            lassoPen.Freeze();
            var fill = new SolidColorBrush(Color.FromArgb(28, 59, 130, 246));
            fill.Freeze();

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(_activeLassoPoints[0].X, _activeLassoPoints[0].Y), true, true);
                for (int i = 1; i < _activeLassoPoints.Count; i++)
                    ctx.LineTo(new Point(_activeLassoPoints[i].X, _activeLassoPoints[i].Y), true, true);
            }
            geo.Freeze();
            dc.DrawGeometry(fill, lassoPen, geo);
        }

        CustomOverlayRenderer?.Invoke(dc, _transform);
        dc.Pop();

        // Screen-space eraser ring
        if (CurrentTool == ActiveTool.Eraser && CurrentEraserMode != EraserMode.RegionLasso && _hasMouseHover)
        {
            var ringPen = new Pen(new SolidColorBrush(Color.FromArgb(200, 220, 38, 38)), 1.5);
            ringPen.Freeze();
            var fill = new SolidColorBrush(Color.FromArgb(30, 239, 68, 68));
            fill.Freeze();
            dc.DrawEllipse(fill, ringPen, _mouseHoverScreenPos, EraserRadius, EraserRadius);
        }
    }

    #endregion
}
