using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BHT.Core.Canvas;
using BHT.Core.Models;

namespace BHT.DrawingTools;

public sealed class VirtualInstrumentState
{
    public bool IsVisible { get; set; }
    public InstrumentKind Kind { get; set; } = InstrumentKind.Ruler;
    public double X { get; set; } = 220;
    public double Y { get; set; } = 220;
    public double AngleDegrees { get; set; } = 0;
    public double RulerLength { get; set; } = 460;
    public double ProtractorRadius { get; set; } = 160;
    public double CompassRadius { get; set; } = 120;
    public double CompassSweepDegrees { get; set; } = 360;
    public double SetSquareSize { get; set; } = 240;

    // Drag interaction mode
    private enum DragMode { None, Move, Rotate, ResizeCompass }
    private DragMode _dragMode;
    private Point _lastWorldPt;

    public bool TryPointerDown(double wx, double wy)
    {
        if (!IsVisible) return false;
        _lastWorldPt = new Point(wx, wy);

        switch (Kind)
        {
            case InstrumentKind.Ruler:
            {
                var rotHandle = GetRulerRotateHandle();
                if (Dist(wx, wy, rotHandle.X, rotHandle.Y) <= 18)
                {
                    _dragMode = DragMode.Rotate;
                    return true;
                }
                if (IsInsideRuler(wx, wy))
                {
                    _dragMode = DragMode.Move;
                    return true;
                }
                return false;
            }
            case InstrumentKind.Protractor:
            {
                double d = Dist(wx, wy, X, Y);
                if (d >= ProtractorRadius - 20 && d <= ProtractorRadius + 16)
                {
                    _dragMode = DragMode.Rotate;
                    return true;
                }
                if (d < ProtractorRadius)
                {
                    _dragMode = DragMode.Move;
                    return true;
                }
                return false;
            }
            case InstrumentKind.Compass:
            {
                var legTip = GetCompassTip();
                if (Dist(wx, wy, legTip.X, legTip.Y) <= 20)
                {
                    _dragMode = DragMode.ResizeCompass;
                    return true;
                }
                if (Dist(wx, wy, X, Y) <= 24)
                {
                    _dragMode = DragMode.Move;
                    return true;
                }
                return false;
            }
            case InstrumentKind.SetSquare3060:
            case InstrumentKind.SetSquare45:
            {
                var rot = GetSetSquareRotateHandle();
                if (Dist(wx, wy, rot.X, rot.Y) <= 18)
                {
                    _dragMode = DragMode.Rotate;
                    return true;
                }
                if (Dist(wx, wy, X + SetSquareSize * 0.35, Y + SetSquareSize * 0.35) <= SetSquareSize * 0.65)
                {
                    _dragMode = DragMode.Move;
                    return true;
                }
                return false;
            }
        }
        return false;
    }

    public bool TryPointerMove(double wx, double wy)
    {
        if (!IsVisible || _dragMode == DragMode.None) return false;

        double dx = wx - _lastWorldPt.X;
        double dy = wy - _lastWorldPt.Y;
        _lastWorldPt = new Point(wx, wy);

        switch (_dragMode)
        {
            case DragMode.Move:
                X += dx;
                Y += dy;
                return true;

            case DragMode.Rotate:
                AngleDegrees = Math.Atan2(wy - Y, wx - X) * 180.0 / Math.PI;
                // Snap to nice 5-degree increments if within 1.5 degrees
                double nearest5 = Math.Round(AngleDegrees / 5.0) * 5.0;
                if (Math.Abs(AngleDegrees - nearest5) < 1.2) AngleDegrees = nearest5;
                return true;

            case DragMode.ResizeCompass:
                CompassRadius = Math.Clamp(Dist(wx, wy, X, Y), 25, 450);
                AngleDegrees = Math.Atan2(wy - Y, wx - X) * 180.0 / Math.PI;
                return true;
        }
        return false;
    }

    public void PointerUp() => _dragMode = DragMode.None;

    /// <summary>
    /// If the teacher is drawing near the straightedge of the Ruler or SetSquare, snaps the point onto the edge!
    /// </summary>
    public Point SnapToStraightEdgeIfClose(double wx, double wy, double snapThreshold = 16.0)
    {
        if (!IsVisible) return new Point(wx, wy);
        if (Kind == InstrumentKind.Ruler)
        {
            double rad = AngleDegrees * Math.PI / 180.0;
            double ux = Math.Cos(rad), uy = Math.Sin(rad);
            double px = wx - X, py = wy - Y;
            double along = px * ux + py * uy;
            double perp = px * (-uy) + py * ux;
            if (along >= -10 && along <= RulerLength + 10 && Math.Abs(perp) <= snapThreshold)
            {
                return new Point(X + along * ux, Y + along * uy);
            }
        }
        return new Point(wx, wy);
    }

    public ShapeElement CreateCircleFromCompass(string colorHex, double thickness)
    {
        double r = CompassRadius;
        return new ShapeElement
        {
            ShapeKind = CompassSweepDegrees >= 359 ? ShapeKind.Circle : ShapeKind.CircularArc,
            X = X - r,
            Y = Y - r,
            Width = r * 2,
            Height = r * 2,
            StrokeColorHex = colorHex,
            StrokeThickness = thickness,
            ArcStartAngle = AngleDegrees,
            ArcSweepAngle = CompassSweepDegrees
        };
    }

    public void Render(DrawingContext dc)
    {
        if (!IsVisible) return;

        switch (Kind)
        {
            case InstrumentKind.Ruler:
                RenderRuler(dc);
                break;
            case InstrumentKind.Protractor:
                RenderProtractor(dc);
                break;
            case InstrumentKind.Compass:
                RenderCompass(dc);
                break;
            case InstrumentKind.SetSquare3060:
            case InstrumentKind.SetSquare45:
                RenderSetSquare(dc, Kind == InstrumentKind.SetSquare45);
                break;
        }
    }

    private void RenderRuler(DrawingContext dc)
    {
        dc.PushTransform(new RotateTransform(AngleDegrees, X, Y));
        var bg = new SolidColorBrush(Color.FromArgb(205, 254, 243, 199));
        bg.Freeze();
        var border = new Pen(new SolidColorBrush(Color.FromRgb(180, 83, 9)), 1.6);
        border.Freeze();
        var tickPen = new Pen(new SolidColorBrush(Color.FromRgb(120, 53, 15)), 1.1);
        tickPen.Freeze();
        var textBrush = new SolidColorBrush(Color.FromRgb(120, 53, 15));
        textBrush.Freeze();

        dc.DrawRoundedRectangle(bg, border, new Rect(X, Y, RulerLength, 64), 4, 4);

        const double pxPerCm = 38.0;
        var tf = new Typeface("Segoe UI");
        int maxMm = (int)(RulerLength / (pxPerCm / 10.0));
        for (int mm = 0; mm <= maxMm; mm++)
        {
            double tx = X + mm * (pxPerCm / 10.0);
            double h = mm % 10 == 0 ? 20 : (mm % 5 == 0 ? 13 : 7);
            dc.DrawLine(tickPen, new Point(tx, Y), new Point(tx, Y + h));
            if (mm % 10 == 0 && mm > 0)
            {
                var ft = new FormattedText((mm / 10).ToString(CultureInfo.InvariantCulture),
                    CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, 11, textBrush, 1.0);
                dc.DrawText(ft, new Point(tx - 4, Y + 22));
            }
        }

        // Angle readout & rotate knob
        var info = new FormattedText($"{AngleDegrees:0.0}°", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, 11, textBrush, 1.0);
        dc.DrawText(info, new Point(X + 12, Y + 42));
        dc.DrawEllipse(Brushes.Orange, border, new Point(X + RulerLength - 22, Y + 32), 9, 9);
        dc.Pop();
    }

    private void RenderProtractor(DrawingContext dc)
    {
        dc.PushTransform(new RotateTransform(AngleDegrees, X, Y));
        var bg = new SolidColorBrush(Color.FromArgb(180, 219, 234, 254));
        bg.Freeze();
        var border = new Pen(new SolidColorBrush(Color.FromRgb(29, 78, 216)), 1.8);
        border.Freeze();
        var tickPen = new Pen(new SolidColorBrush(Color.FromRgb(30, 64, 175)), 1.0);
        tickPen.Freeze();
        var tf = new Typeface("Segoe UI");

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(X - ProtractorRadius, Y), true, true);
            ctx.ArcTo(new Point(X + ProtractorRadius, Y), new Size(ProtractorRadius, ProtractorRadius), 0, false, SweepDirection.Clockwise, true, true);
            ctx.LineTo(new Point(X - ProtractorRadius, Y), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(bg, border, geo);

        for (int deg = 0; deg <= 180; deg += 5)
        {
            double rad = -deg * Math.PI / 180.0;
            double rOuter = ProtractorRadius;
            double rInner = deg % 30 == 0 ? ProtractorRadius - 22 : (deg % 10 == 0 ? ProtractorRadius - 14 : ProtractorRadius - 8);
            dc.DrawLine(tickPen,
                new Point(X + rInner * Math.Cos(rad), Y + rInner * Math.Sin(rad)),
                new Point(X + rOuter * Math.Cos(rad), Y + rOuter * Math.Sin(rad)));
            if (deg % 30 == 0)
            {
                var ft = new FormattedText($"{deg}°", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, 10, Brushes.DarkBlue, 1.0);
                dc.DrawText(ft, new Point(X + (ProtractorRadius - 36) * Math.Cos(rad) - 10, Y + (ProtractorRadius - 36) * Math.Sin(rad) - 6));
            }
        }

        // Center crosshair
        dc.DrawEllipse(Brushes.RoyalBlue, null, new Point(X, Y), 4, 4);
        dc.Pop();
    }

    private void RenderCompass(DrawingContext dc)
    {
        var tip = GetCompassTip();
        var pivot = new Point(X, Y);
        var apex = new Point((pivot.X + tip.X) * 0.5, Math.Min(pivot.Y, tip.Y) - Math.Max(80, CompassRadius * 0.9));

        var guidePen = new Pen(new SolidColorBrush(Color.FromArgb(140, 37, 99, 235)), 1.4) { DashStyle = DashStyles.Dash };
        guidePen.Freeze();
        dc.DrawEllipse(null, guidePen, pivot, CompassRadius, CompassRadius);

        var legPen = new Pen(new SolidColorBrush(Color.FromRgb(51, 65, 85)), 4.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        legPen.Freeze();
        dc.DrawLine(legPen, apex, pivot);
        dc.DrawLine(legPen, apex, tip);

        dc.DrawEllipse(Brushes.Crimson, null, pivot, 6, 6);
        dc.DrawEllipse(Brushes.DodgerBlue, null, tip, 8, 8);
        dc.DrawEllipse(Brushes.SlateGray, null, apex, 7, 7);

        var ft = new FormattedText($"R = {CompassRadius / 38.0:0.0} cm",
            CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.DarkSlateBlue, 1.0);
        dc.DrawText(ft, new Point(tip.X + 12, tip.Y - 10));
    }

    private void RenderSetSquare(DrawingContext dc, bool is45)
    {
        dc.PushTransform(new RotateTransform(AngleDegrees, X, Y));
        double w = SetSquareSize;
        double h = is45 ? SetSquareSize : SetSquareSize * 0.577;

        var bg = new SolidColorBrush(Color.FromArgb(175, 209, 250, 229));
        bg.Freeze();
        var border = new Pen(new SolidColorBrush(Color.FromRgb(5, 150, 105)), 1.8);
        border.Freeze();

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(X, Y), true, true);
            ctx.LineTo(new Point(X + w, Y), true, true);
            ctx.LineTo(new Point(X, Y + h), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(bg, border, geo);
        dc.DrawEllipse(Brushes.MediumSeaGreen, border, new Point(X + w * 0.65, Y + 16), 8, 8);
        dc.Pop();
    }

    private Point GetRulerRotateHandle()
    {
        double rad = AngleDegrees * Math.PI / 180.0;
        double lx = RulerLength - 22;
        double ly = 32;
        return new Point(X + lx * Math.Cos(rad) - ly * Math.Sin(rad), Y + lx * Math.Sin(rad) + ly * Math.Cos(rad));
    }

    private Point GetSetSquareRotateHandle()
    {
        double rad = AngleDegrees * Math.PI / 180.0;
        double lx = SetSquareSize * 0.65;
        double ly = 16;
        return new Point(X + lx * Math.Cos(rad) - ly * Math.Sin(rad), Y + lx * Math.Sin(rad) + ly * Math.Cos(rad));
    }

    private Point GetCompassTip()
    {
        double rad = AngleDegrees * Math.PI / 180.0;
        return new Point(X + CompassRadius * Math.Cos(rad), Y + CompassRadius * Math.Sin(rad));
    }

    private bool IsInsideRuler(double wx, double wy)
    {
        double rad = -AngleDegrees * Math.PI / 180.0;
        double dx = wx - X, dy = wy - Y;
        double lx = dx * Math.Cos(rad) - dy * Math.Sin(rad);
        double ly = dx * Math.Sin(rad) + dy * Math.Cos(rad);
        return lx >= 0 && lx <= RulerLength && ly >= 0 && ly <= 64;
    }

    private static double Dist(double x1, double y1, double x2, double y2) =>
        Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
}
