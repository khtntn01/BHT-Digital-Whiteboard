using BHT.Core.Canvas;
using BHT.Core.Models;

namespace BHT.InkEngine;

public sealed record EraserResult(List<StrokeData> Removed, List<StrokeData> Added)
{
    public bool HasChanges => Removed.Count > 0 || Added.Count > 0;
}

public static class PartialEraserEngine
{
    public static EraserResult ErasePartial(BoardPage page, double cx, double cy, double radius)
    {
        var removed = new List<StrokeData>();
        var added = new List<StrokeData>();

        foreach (var stroke in page.Strokes)
        {
            if (!StrokeMath.DoesStrokeIntersectCircle(stroke, cx, cy, radius))
                continue;

            removed.Add(stroke);
            var fragments = SplitStrokeByEraserCircle(stroke, cx, cy, radius);
            added.AddRange(fragments);
        }

        return new EraserResult(removed, added);
    }

    public static EraserResult EraseWholeStrokes(BoardPage page, double cx, double cy, double radius)
    {
        var removed = page.Strokes
            .Where(s => StrokeMath.DoesStrokeIntersectCircle(s, cx, cy, radius))
            .ToList();
        return new EraserResult(removed, new List<StrokeData>());
    }

    public static EraserResult EraseByLasso(BoardPage page, IReadOnlyList<InkPoint> lasso)
    {
        var removed = page.Strokes
            .Where(s => StrokeMath.DoesStrokeIntersectPolygon(s, lasso))
            .ToList();
        return new EraserResult(removed, new List<StrokeData>());
    }

    public static EraserResult ClearAll(BoardPage page)
    {
        return new EraserResult(page.Strokes.ToList(), new List<StrokeData>());
    }

    private static List<StrokeData> SplitStrokeByEraserCircle(StrokeData stroke, double cx, double cy, double radius)
    {
        double effRadius = radius + stroke.Thickness * 0.35;
        var result = new List<StrokeData>();

        if (stroke.Points.Count == 1)
        {
            var p = stroke.Points[0];
            if (Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy)) > effRadius)
                result.Add(stroke.Clone(newId: true));
            return result;
        }

        // Subdivide segments that cross the eraser boundary for clean cuts
        var currentSegment = new List<InkPoint>();

        for (int i = 0; i < stroke.Points.Count; i++)
        {
            var p = stroke.Points[i];
            bool inside = Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy)) <= effRadius;

            if (!inside)
            {
                // If previous point was inside, interpolate entry boundary point
                if (i > 0 && Math.Sqrt((stroke.Points[i - 1].X - cx) * (stroke.Points[i - 1].X - cx) + (stroke.Points[i - 1].Y - cy) * (stroke.Points[i - 1].Y - cy)) <= effRadius)
                {
                    var boundary = FindCircleExitPoint(stroke.Points[i - 1], p, cx, cy, effRadius);
                    currentSegment.Add(boundary);
                }
                currentSegment.Add(p);
            }
            else
            {
                // If previous point was outside, interpolate exit boundary point and flush segment
                if (i > 0 && currentSegment.Count > 0)
                {
                    var boundary = FindCircleExitPoint(stroke.Points[i - 1], p, cx, cy, effRadius);
                    currentSegment.Add(boundary);
                    FlushSegment(stroke, currentSegment, result);
                    currentSegment = new List<InkPoint>();
                }
                else if (currentSegment.Count > 0)
                {
                    FlushSegment(stroke, currentSegment, result);
                    currentSegment = new List<InkPoint>();
                }
            }

            // Also check if segment between two outside points passes through the circle!
            if (!inside && i < stroke.Points.Count - 1)
            {
                var next = stroke.Points[i + 1];
                bool nextInside = Math.Sqrt((next.X - cx) * (next.X - cx) + (next.Y - cy) * (next.Y - cy)) <= effRadius;
                if (!nextInside && StrokeMath.DistancePointToSegment(cx, cy, p.X, p.Y, next.X, next.Y) <= effRadius)
                {
                    var (enterPt, exitPt) = SplitSegmentCrossingCircle(p, next, cx, cy, effRadius);
                    if (enterPt.HasValue && exitPt.HasValue)
                    {
                        currentSegment.Add(enterPt.Value);
                        FlushSegment(stroke, currentSegment, result);
                        currentSegment = new List<InkPoint> { exitPt.Value };
                    }
                }
            }
        }

        if (currentSegment.Count > 0)
            FlushSegment(stroke, currentSegment, result);

        return result;
    }

    private static void FlushSegment(StrokeData template, List<InkPoint> pts, List<StrokeData> output)
    {
        if (pts.Count < 2 && StrokeMath.PolylineLength(pts) < 1.0)
            return;

        var copy = template.Clone(newId: true);
        copy.Points = pts;
        copy.OriginalPoints = null;
        output.Add(copy);
    }

    private static InkPoint FindCircleExitPoint(in InkPoint a, in InkPoint b, double cx, double cy, double r)
    {
        double lo = 0, hi = 1;
        bool aInside = Math.Sqrt((a.X - cx) * (a.X - cx) + (a.Y - cy) * (a.Y - cy)) <= r;
        for (int iter = 0; iter < 12; iter++)
        {
            double mid = (lo + hi) * 0.5;
            double mx = a.X + (b.X - a.X) * mid;
            double my = a.Y + (b.Y - a.Y) * mid;
            bool mInside = Math.Sqrt((mx - cx) * (mx - cx) + (my - cy) * (my - cy)) <= r;
            if (mInside == aInside) lo = mid;
            else hi = mid;
        }
        double t = (lo + hi) * 0.5;
        return new InkPoint(
            a.X + (b.X - a.X) * t,
            a.Y + (b.Y - a.Y) * t,
            (float)(a.Pressure + (b.Pressure - a.Pressure) * t),
            a.TiltX, a.TiltY, a.TimestampMs);
    }

    private static (InkPoint? Enter, InkPoint? Exit) SplitSegmentCrossingCircle(
        in InkPoint a, in InkPoint b, double cx, double cy, double r)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double fx = a.X - cx;
        double fy = a.Y - cy;

        double A = dx * dx + dy * dy;
        if (A < 1e-9) return (null, null);
        double B = 2 * (fx * dx + fy * dy);
        double C = fx * fx + fy * fy - r * r;
        double disc = B * B - 4 * A * C;
        if (disc <= 0) return (null, null);

        double sqrtDisc = Math.Sqrt(disc);
        double t1 = Math.Clamp((-B - sqrtDisc) / (2 * A), 0.0, 1.0);
        double t2 = Math.Clamp((-B + sqrtDisc) / (2 * A), 0.0, 1.0);
        if (t2 - t1 < 0.01) return (null, null);

        var p1 = new InkPoint(a.X + dx * t1, a.Y + dy * t1, a.Pressure, a.TiltX, a.TiltY, a.TimestampMs);
        var p2 = new InkPoint(a.X + dx * t2, a.Y + dy * t2, b.Pressure, b.TiltX, b.TiltY, b.TimestampMs);
        return (p1, p2);
    }
}
