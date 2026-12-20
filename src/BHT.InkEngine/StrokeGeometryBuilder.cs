using System.Windows;
using System.Windows.Media;
using BHT.Core.Models;

namespace BHT.InkEngine;

public static class StrokeGeometryBuilder
{
    public static Color ParseColor(string hex, double opacity = 1.0)
    {
        try
        {
            var obj = ColorConverter.ConvertFromString(hex);
            if (obj is Color c)
            {
                byte a = (byte)Math.Clamp(c.A * opacity, 0, 255);
                return Color.FromArgb(a, c.R, c.G, c.B);
            }
        }
        catch { }
        return Color.FromArgb((byte)Math.Clamp(255 * opacity, 0, 255), 17, 24, 39);
    }

    public static SolidColorBrush CreateFrozenBrush(string hex, double opacity = 1.0)
    {
        var brush = new SolidColorBrush(ParseColor(hex, opacity));
        brush.Freeze();
        return brush;
    }

    public static void DrawStroke(DrawingContext dc, StrokeData stroke)
    {
        if (stroke.Points.Count == 0) return;

        double effectiveOpacity = stroke.PenType == PenType.Highlighter
            ? Math.Min(stroke.Opacity, 0.45)
            : stroke.Opacity;

        if (stroke.PenType == PenType.LaserPointer)
        {
            DrawLaserStroke(dc, stroke.Points, stroke.ColorHex, stroke.Thickness, stroke.Opacity);
            return;
        }

        if (stroke.PenType == PenType.Highlighter)
        {
            DrawHighlighterStroke(dc, stroke, effectiveOpacity);
            return;
        }

        if (stroke.PenType == PenType.Pencil)
        {
            DrawPencilStroke(dc, stroke, effectiveOpacity);
            return;
        }

        var brush = CreateFrozenBrush(stroke.ColorHex, effectiveOpacity);
        var geometry = BuildVariableWidthRibbon(stroke);
        if (geometry != null)
        {
            dc.DrawGeometry(brush, null, geometry);
        }
    }

    public static void DrawLaserStroke(DrawingContext dc, IReadOnlyList<InkPoint> points, string colorHex, double thickness, double opacity)
    {
        if (points.Count == 0) return;
        var baseColor = ParseColor(colorHex, 1.0);
        var outerBrush = new SolidColorBrush(Color.FromArgb((byte)(90 * opacity), baseColor.R, baseColor.G, baseColor.B));
        outerBrush.Freeze();
        var midBrush = new SolidColorBrush(Color.FromArgb((byte)(180 * opacity), baseColor.R, baseColor.G, baseColor.B));
        midBrush.Freeze();
        var coreBrush = new SolidColorBrush(Color.FromArgb((byte)(255 * opacity), 255, 255, 255));
        coreBrush.Freeze();

        var path = BuildSmoothCenterlineGeometry(points);
        if (path == null) return;

        var outerPen = new Pen(outerBrush, thickness * 2.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var midPen = new Pen(midBrush, thickness * 1.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var corePen = new Pen(coreBrush, Math.Max(1.5, thickness * 0.45)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        outerPen.Freeze();
        midPen.Freeze();
        corePen.Freeze();

        dc.DrawGeometry(null, outerPen, path);
        dc.DrawGeometry(null, midPen, path);
        dc.DrawGeometry(null, corePen, path);
    }

    private static void DrawHighlighterStroke(DrawingContext dc, StrokeData stroke, double opacity)
    {
        var brush = CreateFrozenBrush(stroke.ColorHex, opacity);
        var path = BuildSmoothCenterlineGeometry(stroke.Points);
        if (path == null)
        {
            var p = stroke.Points[0];
            dc.DrawRectangle(brush, null, new Rect(p.X - stroke.Thickness * 0.5, p.Y - stroke.Thickness * 0.5, stroke.Thickness, stroke.Thickness));
            return;
        }
        var pen = new Pen(brush, stroke.Thickness)
        {
            StartLineCap = PenLineCap.Flat,
            EndLineCap = PenLineCap.Flat,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, path);
    }

    private static void DrawPencilStroke(DrawingContext dc, StrokeData stroke, double opacity)
    {
        // Graphite look: slightly textured primary stroke + subtle soft edge
        var coreBrush = CreateFrozenBrush(stroke.ColorHex, opacity * 0.78);
        var geometry = BuildVariableWidthRibbon(stroke);
        if (geometry != null)
        {
            dc.DrawGeometry(coreBrush, null, geometry);
        }

        // Add subtle graphite grain dots along longer segments
        if (stroke.Points.Count >= 2)
        {
            var grainBrush = CreateFrozenBrush(stroke.ColorHex, opacity * 0.35);
            for (int i = 0; i < stroke.Points.Count; i += 2)
            {
                var p = stroke.Points[i];
                double tilt = (Math.Abs(p.TiltX) + Math.Abs(p.TiltY)) / 90.0;
                double spread = stroke.Thickness * (0.35 + tilt * 0.8);
                double hash = Math.Sin(p.X * 12.9898 + p.Y * 78.233) * 43758.5453;
                double frac = hash - Math.Floor(hash);
                double gx = p.X + (frac - 0.5) * spread;
                double gy = p.Y + (((frac * 7.13) % 1.0) - 0.5) * spread;
                dc.DrawEllipse(grainBrush, null, new Point(gx, gy), 0.7, 0.7);
            }
        }
    }

    public static Geometry? BuildSmoothCenterlineGeometry(IReadOnlyList<InkPoint> points)
    {
        if (points.Count == 0) return null;
        if (points.Count == 1)
        {
            return new EllipseGeometry(new Point(points[0].X, points[0].Y), 0.5, 0.5);
        }

        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(new Point(points[0].X, points[0].Y), false, false);

        if (points.Count == 2)
        {
            ctx.LineTo(new Point(points[1].X, points[1].Y), true, true);
        }
        else
        {
            for (int i = 1; i < points.Count - 1; i++)
            {
                var p0 = points[i];
                var p1 = points[i + 1];
                var mid = new Point((p0.X + p1.X) * 0.5, (p0.Y + p1.Y) * 0.5);
                ctx.QuadraticBezierTo(new Point(p0.X, p0.Y), mid, true, true);
            }
            var last = points[^1];
            ctx.LineTo(new Point(last.X, last.Y), true, true);
        }

        geo.Freeze();
        return geo;
    }

    public static Geometry? BuildVariableWidthRibbon(StrokeData stroke)
    {
        var pts = stroke.Points;
        if (pts.Count == 0) return null;
        if (pts.Count == 1)
        {
            double r = ComputeHalfWidth(stroke, pts[0], 1, 0, 1.0);
            var ell = new EllipseGeometry(new Point(pts[0].X, pts[0].Y), r, r);
            ell.Freeze();
            return ell;
        }

        // Densify / smooth points slightly via midpoint subdivision for silky curves
        var smooth = SubdivideSmooth(pts);
        int n = smooth.Count;
        var left = new Point[n];
        var right = new Point[n];

        for (int i = 0; i < n; i++)
        {
            double dx, dy;
            if (i == 0)
            {
                dx = smooth[1].X - smooth[0].X;
                dy = smooth[1].Y - smooth[0].Y;
            }
            else if (i == n - 1)
            {
                dx = smooth[n - 1].X - smooth[n - 2].X;
                dy = smooth[n - 1].Y - smooth[n - 2].Y;
            }
            else
            {
                dx = smooth[i + 1].X - smooth[i - 1].X;
                dy = smooth[i + 1].Y - smooth[i - 1].Y;
            }

            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6)
            {
                dx = 1;
                dy = 0;
                len = 1;
            }
            double ux = dx / len;
            double uy = dy / len;
            double nx = -uy;
            double ny = ux;

            double velocity = 0;
            if (i > 0)
            {
                double dt = Math.Max(1.0, smooth[i].TimestampMs - smooth[i - 1].TimestampMs);
                velocity = smooth[i].DistanceTo(smooth[i - 1]) / dt;
            }

            double halfW = ComputeHalfWidth(stroke, smooth[i], ux, uy, velocity);
            // Taper ends subtly for Fountain & Calligraphy
            if ((stroke.PenType == PenType.Fountain || stroke.PenType == PenType.Calligraphy) && n > 6)
            {
                if (i < 2) halfW *= (0.65 + i * 0.18);
                if (i > n - 3) halfW *= (0.65 + (n - 1 - i) * 0.18);
            }

            left[i] = new Point(smooth[i].X + nx * halfW, smooth[i].Y + ny * halfW);
            right[i] = new Point(smooth[i].X - nx * halfW, smooth[i].Y - ny * halfW);
        }

        var geo = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(left[0], true, true);
            for (int i = 1; i < n; i++)
                ctx.LineTo(left[i], true, true);

            // Round end cap
            var endP = smooth[^1];
            double endR = Math.Max(0.4, left[^1].X == right[^1].X && left[^1].Y == right[^1].Y
                ? stroke.Thickness * 0.5
                : Math.Sqrt(Math.Pow(left[^1].X - right[^1].X, 2) + Math.Pow(left[^1].Y - right[^1].Y, 2)) * 0.5);
            ctx.ArcTo(right[^1], new Size(endR, endR), 0, false, SweepDirection.Clockwise, true, true);

            for (int i = n - 2; i >= 0; i--)
                ctx.LineTo(right[i], true, true);

            // Round start cap
            double startR = Math.Max(0.4, Math.Sqrt(Math.Pow(left[0].X - right[0].X, 2) + Math.Pow(left[0].Y - right[0].Y, 2)) * 0.5);
            ctx.ArcTo(left[0], new Size(startR, startR), 0, false, SweepDirection.Clockwise, true, true);
        }
        geo.Freeze();
        return geo;
    }

    private static double ComputeHalfWidth(StrokeData stroke, in InkPoint p, double ux, double uy, double velocity)
    {
        double baseHalf = stroke.Thickness * 0.5;
        double pressureFactor = stroke.UsePressure
            ? Math.Clamp(0.35 + p.Pressure * 1.30, 0.25, 1.85)
            : 1.0;

        double tiltExtra = 1.0;
        if (stroke.UseTilt)
        {
            double tiltMag = Math.Clamp((Math.Abs(p.TiltX) + Math.Abs(p.TiltY)) / 90.0, 0.0, 1.0);
            tiltExtra = 1.0 + tiltMag * 0.45;
        }

        return stroke.PenType switch
        {
            PenType.Regular => baseHalf * pressureFactor,
            PenType.Marker => baseHalf * (0.85 + 0.30 * p.Pressure),
            PenType.Pencil => baseHalf * Math.Clamp(0.30 + p.Pressure * 0.95, 0.25, 1.35) * tiltExtra,
            PenType.Fountain => baseHalf * pressureFactor * Math.Clamp(1.12 - velocity * 0.08, 0.68, 1.20),
            PenType.Calligraphy => ComputeCalligraphyHalfWidth(baseHalf, pressureFactor, ux, uy),
            PenType.Highlighter => baseHalf,
            _ => baseHalf * pressureFactor
        };
    }

    private static double ComputeCalligraphyHalfWidth(double baseHalf, double pressureFactor, double ux, double uy)
    {
        // 42-degree nib angle: stroke perpendicular to nib is thick, parallel is hairline
        const double nibAngleRad = 42.0 * Math.PI / 180.0;
        double nibX = Math.Cos(nibAngleRad);
        double nibY = Math.Sin(nibAngleRad);
        double cross = Math.Abs(ux * nibY - uy * nibX);
        double directional = 0.22 + 0.98 * cross;
        return baseHalf * 1.25 * directional * Math.Clamp(0.65 + pressureFactor * 0.45, 0.55, 1.45);
    }

    private static List<InkPoint> SubdivideSmooth(IReadOnlyList<InkPoint> pts)
    {
        if (pts.Count <= 2) return pts.ToList();
        var result = new List<InkPoint>(pts.Count * 2);
        result.Add(pts[0]);

        for (int i = 1; i < pts.Count - 1; i++)
        {
            var prev = pts[i - 1];
            var curr = pts[i];
            var next = pts[i + 1];

            // Blend point slightly toward midpoint for subtle jitter elimination without losing sharp corners
            double dist = prev.DistanceTo(curr) + curr.DistanceTo(next);
            if (dist > 4.0)
            {
                var q1 = Lerp(prev, curr, 0.75);
                var q2 = Lerp(curr, next, 0.25);
                result.Add(q1);
                result.Add(new InkPoint(
                    (q1.X + curr.X * 2 + q2.X) * 0.25,
                    (q1.Y + curr.Y * 2 + q2.Y) * 0.25,
                    curr.Pressure, curr.TiltX, curr.TiltY, curr.TimestampMs));
                result.Add(q2);
            }
            else
            {
                result.Add(curr);
            }
        }
        result.Add(pts[^1]);
        return result;
    }

    private static InkPoint Lerp(in InkPoint a, in InkPoint b, double t) => new(
        a.X + (b.X - a.X) * t,
        a.Y + (b.Y - a.Y) * t,
        (float)(a.Pressure + (b.Pressure - a.Pressure) * t),
        (float)(a.TiltX + (b.TiltX - a.TiltX) * t),
        (float)(a.TiltY + (b.TiltY - a.TiltY) * t),
        a.TimestampMs + (b.TimestampMs - a.TimestampMs) * t);
}
