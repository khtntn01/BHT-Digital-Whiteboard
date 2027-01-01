using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.InkEngine;

namespace BHT.DrawingTools;

public static class ShapeRenderer
{
    public static void RenderShape(DrawingContext dc, ShapeElement shape)
    {
        var strokeBrush = StrokeGeometryBuilder.CreateFrozenBrush(shape.StrokeColorHex, shape.Opacity);
        var fillBrush = StrokeGeometryBuilder.CreateFrozenBrush(shape.FillColorHex, shape.Opacity);
        var pen = new Pen(strokeBrush, shape.StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        if (string.Equals(shape.LineDashPattern, "Dot", StringComparison.OrdinalIgnoreCase))
            pen.DashStyle = DashStyles.Dot;
        else if (string.Equals(shape.LineDashPattern, "DashDot", StringComparison.OrdinalIgnoreCase))
            pen.DashStyle = DashStyles.DashDot;
        else if (shape.ShapeKind == ShapeKind.DashedLine || shape.IsDashed || string.Equals(shape.LineDashPattern, "Dash", StringComparison.OrdinalIgnoreCase))
            pen.DashStyle = new DashStyle(new[] { 4.0, 3.0 }, 0);
        pen.Freeze();

        bool hasRotation = Math.Abs(shape.RotationDegrees) > 0.01;
        if (hasRotation)
        {
            dc.PushTransform(new RotateTransform(
                shape.RotationDegrees,
                shape.X + shape.Width * 0.5,
                shape.Y + shape.Height * 0.5));
        }

        switch (shape.ShapeKind)
        {
            case ShapeKind.Line:
            case ShapeKind.DashedLine:
            case ShapeKind.Arrow:
            {
                var (p1, p2) = GetEndpoints(shape);
                dc.DrawLine(pen, p1, p2);
                double headSz = Math.Max(8, Math.Max(shape.ArrowHeadSize, shape.StrokeThickness * 3.5));
                string endStyle = ResolveArrowStyle(shape, isEnd: true);
                string startStyle = ResolveArrowStyle(shape, isEnd: false);
                if (!string.Equals(endStyle, "None", StringComparison.OrdinalIgnoreCase))
                    DrawLineEndMarker(dc, strokeBrush, shape.StrokeThickness, p1, p2, headSz, endStyle);
                if (!string.Equals(startStyle, "None", StringComparison.OrdinalIgnoreCase))
                    DrawLineEndMarker(dc, strokeBrush, shape.StrokeThickness, p2, p1, headSz, startStyle);
                break;
            }

            case ShapeKind.Circle:
            {
                double d = Math.Min(Math.Abs(shape.Width), Math.Abs(shape.Height));
                double r = Math.Max(2, d * 0.5);
                var center = new Point(shape.X + shape.Width * 0.5, shape.Y + shape.Height * 0.5);
                dc.DrawEllipse(fillBrush, pen, center, r, r);

                if (shape.ShowRadius && r >= 10)
                {
                    const double radAngle = -0.6; // ~ -34 deg
                    var edgePt = new Point(center.X + r * Math.Cos(radAngle), center.Y + r * Math.Sin(radAngle));
                    var radPen = new Pen(strokeBrush, Math.Max(1.0, shape.StrokeThickness * 0.75))
                    {
                        DashStyle = new DashStyle(new[] { 4.0, 3.0 }, 0)
                    };
                    radPen.Freeze();
                    dc.DrawLine(radPen, center, edgePt);
                    var midPt = new Point((center.X + edgePt.X) * 0.5 - 6, (center.Y + edgePt.Y) * 0.5 - 18);
                    DrawLabel(dc, "R", midPt.X, midPt.Y, 13, strokeBrush, new Typeface("Segoe UI"));
                }

                if (shape.ShowCenter)
                {
                    double dotR = Math.Max(3.0, Math.Min(6.5, shape.StrokeThickness * 1.2 + 1.5));
                    dc.DrawEllipse(strokeBrush, null, center, dotR, dotR);
                    if (!string.IsNullOrWhiteSpace(shape.CenterLabel))
                        DrawLabel(dc, shape.CenterLabel.Trim(), center.X + dotR + 4, center.Y + 2, 14, strokeBrush, new Typeface("Segoe UI"));
                }
                break;
            }

            case ShapeKind.Ellipse:
            {
                var center = new Point(shape.X + shape.Width * 0.5, shape.Y + shape.Height * 0.5);
                dc.DrawEllipse(fillBrush, pen, center, Math.Max(2, shape.Width * 0.5), Math.Max(2, shape.Height * 0.5));
                if (shape.ShowCenter)
                {
                    double dotR = Math.Max(3.0, Math.Min(6.5, shape.StrokeThickness * 1.2 + 1.5));
                    dc.DrawEllipse(strokeBrush, null, center, dotR, dotR);
                    if (!string.IsNullOrWhiteSpace(shape.CenterLabel))
                        DrawLabel(dc, shape.CenterLabel.Trim(), center.X + dotR + 4, center.Y + 2, 14, strokeBrush, new Typeface("Segoe UI"));
                }
                break;
            }

            case ShapeKind.Square:
            {
                double side = Math.Min(shape.Width, shape.Height);
                var sqRect = new Rect(shape.X, shape.Y, Math.Max(2, side), Math.Max(2, side));
                dc.DrawRectangle(fillBrush, pen, sqRect);
                if (shape.ShowSpecialPoints)
                {
                    DrawSpecialPoints(dc, strokeBrush, shape.StrokeThickness,
                        new[] { sqRect.TopLeft, sqRect.TopRight, sqRect.BottomRight, sqRect.BottomLeft },
                        new Point(sqRect.X + sqRect.Width * 0.5, sqRect.Y + sqRect.Height * 0.5),
                        shape.CenterLabel);
                }
                break;
            }

            case ShapeKind.Rectangle:
            {
                var rect = new Rect(shape.X, shape.Y, Math.Max(2, shape.Width), Math.Max(2, shape.Height));
                dc.DrawRectangle(fillBrush, pen, rect);
                if (shape.ShowSpecialPoints)
                {
                    DrawSpecialPoints(dc, strokeBrush, shape.StrokeThickness,
                        new[] { rect.TopLeft, rect.TopRight, rect.BottomRight, rect.BottomLeft },
                        new Point(rect.X + rect.Width * 0.5, rect.Y + rect.Height * 0.5),
                        shape.CenterLabel);
                }
                break;
            }

            case ShapeKind.Triangle:
            {
                var pA = new Point(shape.X + shape.Width * 0.5, shape.Y);
                var pB = new Point(shape.X + shape.Width, shape.Y + shape.Height);
                var pC = new Point(shape.X, shape.Y + shape.Height);
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(pA, true, true);
                    ctx.LineTo(pB, true, true);
                    ctx.LineTo(pC, true, true);
                }
                geo.Freeze();
                dc.DrawGeometry(fillBrush, pen, geo);
                if (shape.ShowSpecialPoints)
                {
                    var centroid = new Point((pA.X + pB.X + pC.X) / 3.0, (pA.Y + pB.Y + pC.Y) / 3.0);
                    string lbl = string.IsNullOrWhiteSpace(shape.CenterLabel) || shape.CenterLabel == "O" ? "G" : shape.CenterLabel;
                    DrawSpecialPoints(dc, strokeBrush, shape.StrokeThickness, new[] { pA, pB, pC }, centroid, lbl);
                }
                break;
            }

            case ShapeKind.Polygon:
            {
                // Regular hexagon by default (or custom ControlPoints if provided)
                var polyPts = new List<Point>();
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    if (shape.ControlPoints.Count >= 3)
                    {
                        for (int i = 0; i < shape.ControlPoints.Count; i++)
                        {
                            var pt = new Point(shape.ControlPoints[i].X, shape.ControlPoints[i].Y);
                            polyPts.Add(pt);
                            if (i == 0) ctx.BeginFigure(pt, true, true);
                            else ctx.LineTo(pt, true, true);
                        }
                    }
                    else
                    {
                        int sides = Math.Clamp(shape.PolygonSides, 3, 24);
                        double cx = shape.X + shape.Width * 0.5;
                        double cy = shape.Y + shape.Height * 0.5;
                        double rx = Math.Max(4, shape.Width * 0.5);
                        double ry = Math.Max(4, shape.Height * 0.5);
                        for (int i = 0; i < sides; i++)
                        {
                            double ang = -Math.PI / 2 + i * 2 * Math.PI / sides;
                            var pt = new Point(cx + rx * Math.Cos(ang), cy + ry * Math.Sin(ang));
                            polyPts.Add(pt);
                            if (i == 0) ctx.BeginFigure(pt, true, true);
                            else ctx.LineTo(pt, true, true);
                        }
                    }
                }
                geo.Freeze();
                dc.DrawGeometry(fillBrush, pen, geo);
                if (shape.ShowSpecialPoints && polyPts.Count > 0)
                {
                    var centerPt = new Point(polyPts.Average(p => p.X), polyPts.Average(p => p.Y));
                    DrawSpecialPoints(dc, strokeBrush, shape.StrokeThickness, polyPts, centerPt, shape.CenterLabel);
                }
                break;
            }

            case ShapeKind.Curve:
            {
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    if (shape.ControlPoints.Count > 3)
                    {
                        // Multi-point smooth curve (e.g., plotted y = f(x) function graph or zigzag)
                        ctx.BeginFigure(new Point(shape.ControlPoints[0].X, shape.ControlPoints[0].Y), false, false);
                        for (int i = 1; i < shape.ControlPoints.Count; i++)
                            ctx.LineTo(new Point(shape.ControlPoints[i].X, shape.ControlPoints[i].Y), true, true);
                    }
                    else
                    {
                        var p0 = new Point(shape.X, shape.Y + shape.Height);
                        var pCtrl = new Point(shape.X + shape.Width * 0.5, shape.Y + shape.Height * shape.CurveBulge);
                        var p2 = new Point(shape.X + shape.Width, shape.Y + shape.Height);
                        if (shape.ControlPoints.Count == 3)
                        {
                            p0 = new Point(shape.ControlPoints[0].X, shape.ControlPoints[0].Y);
                            pCtrl = new Point(shape.ControlPoints[1].X, shape.ControlPoints[1].Y);
                            p2 = new Point(shape.ControlPoints[2].X, shape.ControlPoints[2].Y);
                        }
                        ctx.BeginFigure(p0, false, false);
                        ctx.QuadraticBezierTo(pCtrl, p2, true, true);
                    }
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);
                break;
            }

            case ShapeKind.CircularArc:
            {
                double cx = shape.X + shape.Width * 0.5;
                double cy = shape.Y + shape.Height * 0.5;
                double rx = Math.Max(4, shape.Width * 0.5);
                double ry = Math.Max(4, shape.Height * 0.5);
                double startRad = shape.ArcStartAngle * Math.PI / 180.0;
                double sweepDeg = Math.Clamp(shape.ArcSweepAngle, 1, 359);
                double endRad = (shape.ArcStartAngle + sweepDeg) * Math.PI / 180.0;

                var startPt = new Point(cx + rx * Math.Cos(startRad), cy + ry * Math.Sin(startRad));
                var endPt = new Point(cx + rx * Math.Cos(endRad), cy + ry * Math.Sin(endRad));
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(startPt, false, false);
                    ctx.ArcTo(endPt, new Size(rx, ry), 0, sweepDeg > 180, SweepDirection.Clockwise, true, true);
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);
                if (shape.ShowCenter)
                {
                    var center = new Point(cx, cy);
                    double dotR = Math.Max(3.0, Math.Min(6.0, shape.StrokeThickness * 1.1 + 1.5));
                    dc.DrawEllipse(strokeBrush, null, center, dotR, dotR);
                    if (!string.IsNullOrWhiteSpace(shape.CenterLabel))
                        DrawLabel(dc, shape.CenterLabel.Trim(), center.X + dotR + 3, center.Y + 2, 13, strokeBrush, new Typeface("Segoe UI"));
                }
                break;
            }

            case ShapeKind.CoordinateAxis:
                DrawCoordinateAxis(dc, shape, pen, strokeBrush);
                break;
        }

        if (hasRotation) dc.Pop();
    }

    private static (Point P1, Point P2) GetEndpoints(ShapeElement shape)
    {
        if (shape.ControlPoints.Count >= 2)
        {
            return (
                new Point(shape.ControlPoints[0].X, shape.ControlPoints[0].Y),
                new Point(shape.ControlPoints[1].X, shape.ControlPoints[1].Y));
        }
        return (new Point(shape.X, shape.Y), new Point(shape.X + shape.Width, shape.Y + shape.Height));
    }

    public static string ResolveArrowStyle(ShapeElement shape, bool isEnd)
    {
        if (isEnd)
        {
            if (string.IsNullOrWhiteSpace(shape.ArrowEndStyle) ||
                string.Equals(shape.ArrowEndStyle, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                return shape.ShapeKind == ShapeKind.Arrow ? "Triangle" : "None";
            }
            return shape.ArrowEndStyle;
        }

        if (string.IsNullOrWhiteSpace(shape.ArrowStartStyle) ||
            string.Equals(shape.ArrowStartStyle, "None", StringComparison.OrdinalIgnoreCase))
        {
            return shape.ShowArrowAtStart ? "Triangle" : "None";
        }
        return shape.ArrowStartStyle;
    }

    private static void DrawSpecialPoints(
        DrawingContext dc,
        Brush brush,
        double strokeThickness,
        IReadOnlyList<Point> vertices,
        Point center,
        string? centerLabel)
    {
        double dotR = Math.Max(3.2, Math.Min(6.0, strokeThickness * 1.1 + 1.6));
        foreach (var v in vertices)
            dc.DrawEllipse(brush, null, v, dotR, dotR);

        dc.DrawEllipse(brush, null, center, dotR * 1.1, dotR * 1.1);
        if (!string.IsNullOrWhiteSpace(centerLabel))
            DrawLabel(dc, centerLabel.Trim(), center.X + dotR + 4, center.Y + 2, 13, brush, new Typeface("Segoe UI"));
    }

    private static void DrawArrowHead(DrawingContext dc, Brush brush, Point p1, Point p2, double headSize)
        => DrawLineEndMarker(dc, brush, 2.0, p1, p2, headSize, "Triangle");

    private static void DrawLineEndMarker(DrawingContext dc, Brush brush, double strokeThickness, Point p1, Point p2, double headSize, string style)
    {
        if (string.Equals(style, "None", StringComparison.OrdinalIgnoreCase))
            return;

        double angle = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X);

        if (string.Equals(style, "Dot", StringComparison.OrdinalIgnoreCase))
        {
            double r = Math.Max(3.0, headSize * 0.34);
            dc.DrawEllipse(brush, null, p2, r, r);
            return;
        }

        if (string.Equals(style, "OpenDot", StringComparison.OrdinalIgnoreCase))
        {
            double r = Math.Max(3.2, headSize * 0.34);
            var ringPen = new Pen(brush, Math.Max(1.6, strokeThickness));
            ringPen.Freeze();
            var fill = new SolidColorBrush(Colors.White);
            fill.Freeze();
            dc.DrawEllipse(fill, ringPen, p2, r, r);
            return;
        }

        if (string.Equals(style, "Bar", StringComparison.OrdinalIgnoreCase))
        {
            double halfLen = headSize * 0.55;
            double perp = angle + Math.PI * 0.5;
            var b1 = new Point(p2.X + halfLen * Math.Cos(perp), p2.Y + halfLen * Math.Sin(perp));
            var b2 = new Point(p2.X - halfLen * Math.Cos(perp), p2.Y - halfLen * Math.Sin(perp));
            var barPen = new Pen(brush, Math.Max(1.8, strokeThickness))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            barPen.Freeze();
            dc.DrawLine(barPen, b1, b2);
            return;
        }

        const double spread = 0.44;
        var a1 = new Point(p2.X - headSize * Math.Cos(angle - spread), p2.Y - headSize * Math.Sin(angle - spread));
        var a2 = new Point(p2.X - headSize * Math.Cos(angle + spread), p2.Y - headSize * Math.Sin(angle + spread));

        if (string.Equals(style, "OpenV", StringComparison.OrdinalIgnoreCase))
        {
            var vPen = new Pen(brush, Math.Max(1.8, strokeThickness))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            vPen.Freeze();
            dc.DrawLine(vPen, a1, p2);
            dc.DrawLine(vPen, a2, p2);
            return;
        }

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(p2, true, true);
            ctx.LineTo(a1, true, true);
            if (string.Equals(style, "Stealth", StringComparison.OrdinalIgnoreCase))
            {
                double indent = headSize * 0.66;
                ctx.LineTo(new Point(p2.X - indent * Math.Cos(angle), p2.Y - indent * Math.Sin(angle)), true, true);
            }
            ctx.LineTo(a2, true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(brush, null, geo);
    }

    private static void DrawCoordinateAxis(DrawingContext dc, ShapeElement shape, Pen pen, Brush labelBrush)
    {
        double left = shape.X;
        double right = shape.X + shape.Width;
        double top = shape.Y;
        double bottom = shape.Y + shape.Height;

        var tickPen = new Pen(labelBrush, Math.Max(1.0, pen.Thickness * 0.6));
        tickPen.Freeze();
        var typeface = new Typeface("Segoe UI");

        bool useExplicit = shape.AxisUseExplicitBounds
                           || Math.Abs(shape.AxisTickStepX - 1.0) > 1e-6
                           || Math.Abs(shape.AxisTickStepY - 1.0) > 1e-6;

        if (!useExplicit)
        {
            double ox = shape.X + shape.Width * 0.5;
            double oy = shape.Y + shape.Height * 0.5;
            double step = Math.Clamp(shape.AxisPixelsPerUnit <= 0 ? 32.0 : shape.AxisPixelsPerUnit, 14.0, 96.0);
            int maxTickX = (int)Math.Floor((shape.Width * 0.5 - 18) / step);
            int maxTickY = (int)Math.Floor((shape.Height * 0.5 - 18) / step);

            if (shape.ShowGridLines)
            {
                var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(46, 100, 116, 139)), 0.9);
                gridPen.Freeze();
                for (int i = -maxTickX; i <= maxTickX; i++)
                {
                    if (i == 0) continue;
                    double gx = ox + i * step;
                    dc.DrawLine(gridPen, new Point(gx, top + 8), new Point(gx, bottom - 8));
                }
                for (int j = -maxTickY; j <= maxTickY; j++)
                {
                    if (j == 0) continue;
                    double gy = oy - j * step;
                    dc.DrawLine(gridPen, new Point(left + 8, gy), new Point(right - 8, gy));
                }
            }

            dc.DrawLine(pen, new Point(left, oy), new Point(right, oy));
            DrawArrowHead(dc, labelBrush, new Point(left, oy), new Point(right, oy), 11);

            dc.DrawLine(pen, new Point(ox, bottom), new Point(ox, top));
            DrawArrowHead(dc, labelBrush, new Point(ox, bottom), new Point(ox, top), 11);

            for (int i = -maxTickX; i <= maxTickX; i++)
            {
                if (i == 0) continue;
                double tx = ox + i * step;
                dc.DrawLine(tickPen, new Point(tx, oy - 4), new Point(tx, oy + 4));
                if (shape.ShowGridNumbers)
                    DrawLabel(dc, i.ToString(CultureInfo.InvariantCulture), tx - 5, oy + 6, 11, labelBrush, typeface);
            }

            for (int j = -maxTickY; j <= maxTickY; j++)
            {
                if (j == 0) continue;
                double ty = oy - j * step;
                dc.DrawLine(tickPen, new Point(ox - 4, ty), new Point(ox + 4, ty));
                if (shape.ShowGridNumbers)
                    DrawLabel(dc, j.ToString(CultureInfo.InvariantCulture), ox + 7, ty - 7, 11, labelBrush, typeface);
            }

            if (shape.ShowAxisNames)
            {
                if (shape.ShowOriginLabel)
                    DrawLabel(dc, "O", ox - 14, oy + 4, 12, labelBrush, typeface);
                DrawLabel(dc, "x", right - 14, oy + 8, 13, labelBrush, typeface);
                DrawLabel(dc, "y", ox + 10, top + 2, 13, labelBrush, typeface);
            }
            return;
        }

        // Explicit min/max + independent stepX / stepY coordinate mapping
        const double pad = 22.0;
        double spanW = Math.Max(40.0, shape.Width - 2.0 * pad);
        double spanH = Math.Max(40.0, shape.Height - 2.0 * pad);

        double xMin = shape.GraphXMin;
        double xMax = shape.GraphXMax > shape.GraphXMin ? shape.GraphXMax : shape.GraphXMin + 12.0;
        double yMin = shape.AxisYMin;
        double yMax = shape.AxisYMax > shape.AxisYMin ? shape.AxisYMax : shape.AxisYMin + 10.0;

        double pxPerX = spanW / (xMax - xMin);
        double pxPerY = spanH / (yMax - yMin);

        double MapX(double u) => (left + pad) + (u - xMin) * pxPerX;
        double MapY(double v) => (bottom - pad) - (v - yMin) * pxPerY;

        double oxLine = Math.Clamp(MapX(0), left + pad, right - pad);
        double oyLine = Math.Clamp(MapY(0), top + pad, bottom - pad);

        double stepX = ComputeSafeTickStep(xMin, xMax, shape.AxisTickStepX);
        double stepY = ComputeSafeTickStep(yMin, yMax, shape.AxisTickStepY);

        var explicitGridPen = new Pen(new SolidColorBrush(Color.FromArgb(46, 100, 116, 139)), 0.9);
        explicitGridPen.Freeze();

        int kMinX = (int)Math.Ceiling(xMin / stepX - 1e-9);
        int kMaxX = (int)Math.Floor(xMax / stepX + 1e-9);
        for (int k = kMinX; k <= kMaxX; k++)
        {
            double ux = Math.Abs(k * stepX) < 1e-10 ? 0.0 : k * stepX;
            double gx = MapX(ux);
            if (shape.ShowGridLines && Math.Abs(gx - oxLine) > 1.5)
                dc.DrawLine(explicitGridPen, new Point(gx, top + 8), new Point(gx, bottom - 8));
        }

        int kMinY = (int)Math.Ceiling(yMin / stepY - 1e-9);
        int kMaxY = (int)Math.Floor(yMax / stepY + 1e-9);
        for (int k = kMinY; k <= kMaxY; k++)
        {
            double uy = Math.Abs(k * stepY) < 1e-10 ? 0.0 : k * stepY;
            double gy = MapY(uy);
            if (shape.ShowGridLines && Math.Abs(gy - oyLine) > 1.5)
                dc.DrawLine(explicitGridPen, new Point(left + 8, gy), new Point(right - 8, gy));
        }

        dc.DrawLine(pen, new Point(left + 4, oyLine), new Point(right - 2, oyLine));
        DrawArrowHead(dc, labelBrush, new Point(left + 4, oyLine), new Point(right - 2, oyLine), 11);

        dc.DrawLine(pen, new Point(oxLine, bottom - 4), new Point(oxLine, top + 2));
        DrawArrowHead(dc, labelBrush, new Point(oxLine, bottom - 4), new Point(oxLine, top + 2), 11);

        for (int k = kMinX; k <= kMaxX; k++)
        {
            double ux = Math.Abs(k * stepX) < 1e-10 ? 0.0 : k * stepX;
            if (Math.Abs(ux) < 1e-9 && xMin <= 0 && xMax >= 0) continue;
            double tx = MapX(ux);
            dc.DrawLine(tickPen, new Point(tx, oyLine - 4), new Point(tx, oyLine + 4));
            if (shape.ShowGridNumbers)
                DrawLabel(dc, FormatAxisTick(ux), tx - 7, oyLine + 6, 10.5, labelBrush, typeface);
        }

        for (int k = kMinY; k <= kMaxY; k++)
        {
            double uy = Math.Abs(k * stepY) < 1e-10 ? 0.0 : k * stepY;
            if (Math.Abs(uy) < 1e-9 && yMin <= 0 && yMax >= 0) continue;
            double ty = MapY(uy);
            dc.DrawLine(tickPen, new Point(oxLine - 4, ty), new Point(oxLine + 4, ty));
            if (shape.ShowGridNumbers)
                DrawLabel(dc, FormatAxisTick(uy), oxLine + 7, ty - 7, 10.5, labelBrush, typeface);
        }

        if (shape.ShowAxisNames)
        {
            if (shape.ShowOriginLabel && xMin <= 0 && xMax >= 0 && yMin <= 0 && yMax >= 0)
                DrawLabel(dc, "O", oxLine - 14, oyLine + 4, 12, labelBrush, typeface);
            DrawLabel(dc, "x", right - 14, oyLine + 6, 13, labelBrush, typeface);
            DrawLabel(dc, "y", oxLine + 10, top + 2, 13, labelBrush, typeface);
        }
    }

    private static double ComputeSafeTickStep(double minVal, double maxVal, double requested)
    {
        double step = requested > 1e-6 ? requested : 1.0;
        double span = Math.Max(1e-3, maxVal - minVal);
        while (span / step > 44.0)
            step *= 2.0;
        return step;
    }

    private static string FormatAxisTick(double val)
    {
        if (Math.Abs(val) < 1e-9) return "0";
        return Math.Abs(val) >= 1000 || Math.Abs(val) < 0.01
            ? val.ToString("0.##", CultureInfo.InvariantCulture)
            : val.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static void DrawLabel(DrawingContext dc, string text, double x, double y, double size, Brush brush, Typeface tf)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, brush, 1.0);
        dc.DrawText(ft, new Point(x, y));
    }

    public static ShapeElement CreateFromDrag(ShapeKind kind, Point startWorld, Point endWorld, string strokeHex, string fillHex, double thickness, bool constrain)
    {
        double x1 = startWorld.X, y1 = startWorld.Y;
        double x2 = endWorld.X, y2 = endWorld.Y;

        if (constrain)
        {
            if (kind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)
            {
                double ang = Math.Atan2(y2 - y1, x2 - x1);
                // Snap every 15° (0°, 15°, 30°, 45°, 60°, 75°, 90°...) when holding Shift
                double snapped = Math.Round(ang / (Math.PI / 12)) * (Math.PI / 12);
                double len = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                x2 = x1 + len * Math.Cos(snapped);
                y2 = y1 + len * Math.Sin(snapped);
            }
            else
            {
                double side = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                x2 = x1 + Math.Sign(x2 - x1 == 0 ? 1 : x2 - x1) * side;
                y2 = y1 + Math.Sign(y2 - y1 == 0 ? 1 : y2 - y1) * side;
            }
        }

        var shape = new ShapeElement
        {
            ShapeKind = kind,
            StrokeColorHex = strokeHex,
            FillColorHex = fillHex,
            StrokeThickness = thickness,
            IsDashed = kind == ShapeKind.DashedLine,
            LineDashPattern = kind == ShapeKind.DashedLine ? "Dash" : "Solid"
        };

        if (kind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)
        {
            shape.ControlPoints = new List<InkPoint> { new(x1, y1), new(x2, y2) };
            shape.X = Math.Min(x1, x2);
            shape.Y = Math.Min(y1, y2);
            shape.Width = Math.Max(4, Math.Abs(x2 - x1));
            shape.Height = Math.Max(4, Math.Abs(y2 - y1));
        }
        else
        {
            shape.X = Math.Min(x1, x2);
            shape.Y = Math.Min(y1, y2);
            shape.Width = Math.Max(8, Math.Abs(x2 - x1));
            shape.Height = Math.Max(8, Math.Abs(y2 - y1));
            if (kind is ShapeKind.Circle or ShapeKind.Square)
            {
                double side = Math.Max(shape.Width, shape.Height);
                shape.Width = side;
                shape.Height = side;
            }
        }

        return shape;
    }

    public static bool HitTest(ShapeElement shape, double wx, double wy, double tol = 8.0)
    {
        if (shape.ShapeKind is ShapeKind.Line or ShapeKind.DashedLine or ShapeKind.Arrow)
        {
            var (p1, p2) = GetEndpoints(shape);
            return StrokeMath.DistancePointToSegment(wx, wy, p1.X, p1.Y, p2.X, p2.Y) <= tol + shape.StrokeThickness;
        }
        if (shape.ShapeKind == ShapeKind.Curve && shape.ControlPoints.Count >= 2)
        {
            double maxDist = tol + shape.StrokeThickness + 4.0;
            for (int i = 1; i < shape.ControlPoints.Count; i++)
            {
                var a = shape.ControlPoints[i - 1];
                var b = shape.ControlPoints[i];
                if (StrokeMath.DistancePointToSegment(wx, wy, a.X, a.Y, b.X, b.Y) <= maxDist)
                    return true;
            }
            return false;
        }
        return shape.Bounds.Inflate(tol).Contains(wx, wy);
    }
}
