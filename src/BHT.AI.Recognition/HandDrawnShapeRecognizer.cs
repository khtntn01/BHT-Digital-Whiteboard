using BHT.Core.Canvas;
using BHT.Core.Models;

namespace BHT.AI.Recognition;

public sealed record RecognizedShapeResult(ShapeElement Shape, string Label, double Confidence);

public static class HandDrawnShapeRecognizer
{
    public static RecognizedShapeResult? RecognizeFromStrokes(IReadOnlyList<StrokeData> strokes)
    {
        if (strokes.Count == 0) return null;

        // Combine points if drawn in 1 continuous stroke, or bounding polygon for multi-stroke closed shapes
        var primary = strokes.Count == 1 ? strokes[0] : MergeStrokesInOrder(strokes);
        if (primary.Points.Count < 2) return null;

        var bounds = primary.Bounds;
        double pathLen = StrokeMath.PolylineLength(primary.Points);
        if (pathLen < 12) return null;

        double chord = primary.Points[0].DistanceTo(primary.Points[^1]);
        double diag = Math.Sqrt(bounds.Width * bounds.Width + bounds.Height * bounds.Height);

        // 1. Open Straight Line or Arrow check
        bool isClosed = chord < Math.Max(22.0, diag * 0.28);
        if (!isClosed && chord / pathLen > 0.88)
        {
            var p1 = primary.Points[0];
            var p2 = primary.Points[^1];
            return new RecognizedShapeResult(
                new ShapeElement
                {
                    ShapeKind = ShapeKind.Line,
                    X = Math.Min(p1.X, p2.X),
                    Y = Math.Min(p1.Y, p2.Y),
                    Width = Math.Max(4, Math.Abs(p2.X - p1.X)),
                    Height = Math.Max(4, Math.Abs(p2.Y - p1.Y)),
                    ControlPoints = new List<InkPoint> { p1, p2 },
                    StrokeColorHex = primary.ColorHex,
                    StrokeThickness = primary.Thickness
                },
                "Đường thẳng",
                0.92);
        }

        // Check multi-stroke arrow (shaft + V-head)
        if (strokes.Count == 2)
        {
            var s0 = strokes[0];
            var s1 = strokes[1];
            double c0 = s0.Points[0].DistanceTo(s0.Points[^1]);
            double l0 = StrokeMath.PolylineLength(s0.Points);
            if (l0 > 20 && c0 / l0 > 0.88 && s1.Bounds.Width < l0 * 0.45 && s1.Bounds.Height < l0 * 0.45)
            {
                var p1 = s0.Points[0];
                var p2 = s0.Points[^1];
                // Ensure arrow points toward the head stroke
                if (p1.DistanceTo(new InkPoint(s1.Bounds.CenterX, s1.Bounds.CenterY)) <
                    p2.DistanceTo(new InkPoint(s1.Bounds.CenterX, s1.Bounds.CenterY)))
                    (p1, p2) = (p2, p1);

                return new RecognizedShapeResult(
                    new ShapeElement
                    {
                        ShapeKind = ShapeKind.Arrow,
                        X = Math.Min(p1.X, p2.X),
                        Y = Math.Min(p1.Y, p2.Y),
                        Width = Math.Max(4, Math.Abs(p2.X - p1.X)),
                        Height = Math.Max(4, Math.Abs(p2.Y - p1.Y)),
                        ControlPoints = new List<InkPoint> { p1, p2 },
                        StrokeColorHex = primary.ColorHex,
                        StrokeThickness = primary.Thickness
                    },
                    "Mũi tên",
                    0.88);
            }
        }

        // 2. Closed Shape Classification via Shoelace Area, Circularity & Ramer-Douglas-Peucker corners
        var pts = primary.Points.ToList();
        double area = ComputePolygonArea(pts);
        double perimeter = pathLen + chord;
        double circularity = perimeter > 1 ? (4.0 * Math.PI * area) / (perimeter * perimeter) : 0;

        // Simplify polygon with adaptive epsilon
        double eps = Math.Max(8.0, diag * 0.065);
        var simplified = DouglasPeucker(pts, eps);
        // Remove duplicate closing vertex
        if (simplified.Count > 2 && simplified[0].DistanceTo(simplified[^1]) < eps * 1.5)
            simplified.RemoveAt(simplified.Count - 1);

        int vertices = simplified.Count;
        double aspect = bounds.Height > 1 ? bounds.Width / bounds.Height : 1.0;

        if (circularity > 0.72 || vertices >= 7)
        {
            bool isCircle = aspect >= 0.78 && aspect <= 1.28;
            double side = (bounds.Width + bounds.Height) * 0.5;
            return new RecognizedShapeResult(
                new ShapeElement
                {
                    ShapeKind = isCircle ? ShapeKind.Circle : ShapeKind.Ellipse,
                    X = bounds.X,
                    Y = bounds.Y,
                    Width = isCircle ? side : bounds.Width,
                    Height = isCircle ? side : bounds.Height,
                    StrokeColorHex = primary.ColorHex,
                    StrokeThickness = primary.Thickness
                },
                isCircle ? "Hình tròn" : "Hình elip",
                Math.Clamp(circularity, 0.75, 0.96));
        }

        if (vertices == 3)
        {
            return new RecognizedShapeResult(
                new ShapeElement
                {
                    ShapeKind = ShapeKind.Triangle,
                    X = bounds.X,
                    Y = bounds.Y,
                    Width = bounds.Width,
                    Height = bounds.Height,
                    StrokeColorHex = primary.ColorHex,
                    StrokeThickness = primary.Thickness
                },
                "Tam giác",
                0.90);
        }

        if (vertices == 4)
        {
            bool isSquare = aspect >= 0.80 && aspect <= 1.25;
            double side = (bounds.Width + bounds.Height) * 0.5;
            return new RecognizedShapeResult(
                new ShapeElement
                {
                    ShapeKind = isSquare ? ShapeKind.Square : ShapeKind.Rectangle,
                    X = bounds.X,
                    Y = bounds.Y,
                    Width = isSquare ? side : bounds.Width,
                    Height = isSquare ? side : bounds.Height,
                    StrokeColorHex = primary.ColorHex,
                    StrokeThickness = primary.Thickness
                },
                isSquare ? "Hình vuông" : "Hình chữ nhật",
                0.89);
        }

        if (vertices >= 5)
        {
            return new RecognizedShapeResult(
                new ShapeElement
                {
                    ShapeKind = ShapeKind.Polygon,
                    X = bounds.X,
                    Y = bounds.Y,
                    Width = bounds.Width,
                    Height = bounds.Height,
                    StrokeColorHex = primary.ColorHex,
                    StrokeThickness = primary.Thickness
                },
                "Đa giác",
                0.82);
        }

        return null;
    }

    private static StrokeData MergeStrokesInOrder(IReadOnlyList<StrokeData> strokes)
    {
        var merged = new StrokeData
        {
            ColorHex = strokes[0].ColorHex,
            Thickness = strokes[0].Thickness
        };
        foreach (var s in strokes)
            merged.Points.AddRange(s.Points);
        return merged;
    }

    private static double ComputePolygonArea(IReadOnlyList<InkPoint> pts)
    {
        if (pts.Count < 3) return 0;
        double sum = 0;
        for (int i = 0; i < pts.Count; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % pts.Count];
            sum += (a.X * b.Y - b.X * a.Y);
        }
        return Math.Abs(sum) * 0.5;
    }

    private static List<InkPoint> DouglasPeucker(IReadOnlyList<InkPoint> pts, double epsilon)
    {
        if (pts.Count < 3) return pts.ToList();
        int index = -1;
        double maxDist = 0;

        for (int i = 1; i < pts.Count - 1; i++)
        {
            double d = StrokeMath.DistancePointToSegment(
                pts[i].X, pts[i].Y, pts[0].X, pts[0].Y, pts[^1].X, pts[^1].Y);
            if (d > maxDist)
            {
                maxDist = d;
                index = i;
            }
        }

        if (maxDist > epsilon && index > 0)
        {
            var left = DouglasPeucker(pts.Take(index + 1).ToList(), epsilon);
            var right = DouglasPeucker(pts.Skip(index).ToList(), epsilon);
            left.RemoveAt(left.Count - 1);
            left.AddRange(right);
            return left;
        }

        return new List<InkPoint> { pts[0], pts[^1] };
    }
}
