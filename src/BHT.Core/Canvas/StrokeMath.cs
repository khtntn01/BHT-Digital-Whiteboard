using BHT.Core.Models;

namespace BHT.Core.Canvas;

public static class StrokeMath
{
    public static double DistancePointToSegment(double px, double py, double ax, double ay, double bx, double by)
    {
        double dx = bx - ax;
        double dy = by - ay;
        double lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-9)
        {
            double ux = px - ax;
            double uy = py - ay;
            return Math.Sqrt(ux * ux + uy * uy);
        }
        double t = Math.Clamp(((px - ax) * dx + (py - ay) * dy) / lenSq, 0.0, 1.0);
        double projX = ax + t * dx;
        double projY = ay + t * dy;
        double rx = px - projX;
        double ry = py - projY;
        return Math.Sqrt(rx * rx + ry * ry);
    }

    public static bool DoesStrokeIntersectCircle(StrokeData stroke, double cx, double cy, double radius)
    {
        if (stroke.Points.Count == 0) return false;
        var effectiveRadius = radius + stroke.Thickness * 0.5;
        if (!stroke.Bounds.Inflate(radius).Contains(cx, cy)) return false;

        if (stroke.Points.Count == 1)
        {
            var p = stroke.Points[0];
            return Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy)) <= effectiveRadius;
        }

        for (int i = 0; i < stroke.Points.Count - 1; i++)
        {
            var a = stroke.Points[i];
            var b = stroke.Points[i + 1];
            if (DistancePointToSegment(cx, cy, a.X, a.Y, b.X, b.Y) <= effectiveRadius)
                return true;
        }
        return false;
    }

    public static bool IsPointInPolygon(double x, double y, IReadOnlyList<InkPoint> polygon)
    {
        if (polygon.Count < 3) return false;
        bool inside = false;
        int j = polygon.Count - 1;
        for (int i = 0; i < polygon.Count; i++)
        {
            var pi = polygon[i];
            var pj = polygon[j];
            if (((pi.Y > y) != (pj.Y > y)) &&
                (x < (pj.X - pi.X) * (y - pi.Y) / ((pj.Y - pi.Y) + 1e-12) + pi.X))
            {
                inside = !inside;
            }
            j = i;
        }
        return inside;
    }

    public static bool DoesStrokeIntersectPolygon(StrokeData stroke, IReadOnlyList<InkPoint> polygon)
    {
        if (stroke.Points.Count == 0 || polygon.Count < 3) return false;
        int insideCount = 0;
        foreach (var p in stroke.Points)
        {
            if (IsPointInPolygon(p.X, p.Y, polygon))
                insideCount++;
        }
        return insideCount > 0;
    }

    public static double PolylineLength(IReadOnlyList<InkPoint> points)
    {
        double len = 0;
        for (int i = 1; i < points.Count; i++)
            len += points[i - 1].DistanceTo(points[i]);
        return len;
    }
}
