using BHT.Core.Canvas;
using BHT.Core.Models;

namespace BHT.AI.Handwriting;

public static class StrokeVectorProcessor
{
    /// <summary>
    /// Smooths jitter & tremor on raw stroke points while preserving sharp cusps and corners
    /// (critical for letters like A, M, N, W, K, dấu hỏi, dấu ngã, dấu mũ ^).
    /// </summary>
    public static List<InkPoint> SmoothVectorStroke(
        IReadOnlyList<InkPoint> raw,
        double strength,
        int iterations = 2,
        double stemStraightenStrength = 0.0,
        double ovalHarmonyStrength = 0.0)
    {
        if (raw.Count <= 2 || strength <= 0.01) return raw.ToList();

        var pts = ResampleUniform(raw, Math.Clamp(2.2 - strength * 0.4, 1.4, 3.0));
        if (pts.Count <= 3) return pts;

        var cusps = DetectCusps(pts, cuspAngleDegrees: 58.0);

        for (int iter = 0; iter < iterations; iter++)
        {
            var next = new List<InkPoint>(pts.Count);
            next.Add(pts[0]);

            for (int i = 1; i < pts.Count - 1; i++)
            {
                if (cusps[i])
                {
                    next.Add(pts[i]);
                    continue;
                }

                double sx, sy;
                float sp;
                if (i >= 2 && i <= pts.Count - 3 && !cusps[i - 1] && !cusps[i + 1])
                {
                    sx = (-3 * pts[i - 2].X + 12 * pts[i - 1].X + 17 * pts[i].X + 12 * pts[i + 1].X - 3 * pts[i + 2].X) / 35.0;
                    sy = (-3 * pts[i - 2].Y + 12 * pts[i - 1].Y + 17 * pts[i].Y + 12 * pts[i + 1].Y - 3 * pts[i + 2].Y) / 35.0;
                    sp = (pts[i - 1].Pressure + 2 * pts[i].Pressure + pts[i + 1].Pressure) / 4f;
                }
                else
                {
                    sx = 0.25 * pts[i - 1].X + 0.50 * pts[i].X + 0.25 * pts[i + 1].X;
                    sy = 0.25 * pts[i - 1].Y + 0.50 * pts[i].Y + 0.25 * pts[i + 1].Y;
                    sp = (pts[i - 1].Pressure + 2 * pts[i].Pressure + pts[i + 1].Pressure) / 4f;
                }

                double w = Math.Clamp(strength, 0.0, 1.0);
                next.Add(pts[i] with
                {
                    X = pts[i].X + (sx - pts[i].X) * w,
                    Y = pts[i].Y + (sy - pts[i].Y) * w,
                    Pressure = (float)(pts[i].Pressure + (sp - pts[i].Pressure) * w)
                });
            }

            next.Add(pts[^1]);
            pts = next;
        }

        // Straighten linear stems/bars between genuine post-smoothing cusps (t, l, H, T, A, E, gạch đ, dấu huyền/sắc)
        if (stemStraightenStrength > 0.05)
        {
            var postCusps = DetectCusps(pts, cuspAngleDegrees: 62.0);
            pts = RegularizeStraightSubstrokes(pts, postCusps, stemStraightenStrength);
        }

        // Harmonize closed/near-closed ovals & loops (o, a, e, c, d, g, p, q)
        if (ovalHarmonyStrength > 0.05)
        {
            pts = HarmonizeClosedLoop(pts, ovalHarmonyStrength);
        }

        return pts;
    }

    private static List<InkPoint> RegularizeStraightSubstrokes(List<InkPoint> pts, bool[] cusps, double strength)
    {
        var result = pts.ToList();
        var cuspIndices = new List<int>();
        for (int i = 0; i < cusps.Length; i++)
            if (cusps[i]) cuspIndices.Add(i);

        if (cuspIndices.Count < 2) return result;

        for (int ci = 0; ci < cuspIndices.Count - 1; ci++)
        {
            int start = cuspIndices[ci];
            int end = cuspIndices[ci + 1];
            if (end - start < 3) continue;

            var pA = result[start];
            var pB = result[end];
            double chord = pA.DistanceTo(pB);
            if (chord < 8.0) continue;

            double arc = 0;
            for (int k = start + 1; k <= end; k++)
                arc += result[k - 1].DistanceTo(result[k]);

            double linearity = arc > 1e-3 ? chord / arc : 1.0;
            if (linearity < 0.89) continue;

            // Snap nearly-horizontal or nearly-vertical stems crisply when strength is high
            if (strength >= 0.65)
            {
                double dx = pB.X - pA.X;
                double dy = pB.Y - pA.Y;
                double snapBlend = Math.Clamp((strength - 0.5) * 1.4, 0.0, 0.85);
                if (Math.Abs(dy) < Math.Abs(dx) * 0.14)
                {
                    double midY = (pA.Y + pB.Y) * 0.5;
                    pA = pA with { Y = pA.Y + (midY - pA.Y) * snapBlend };
                    pB = pB with { Y = pB.Y + (midY - pB.Y) * snapBlend };
                    result[start] = pA;
                    result[end] = pB;
                }
                else if (Math.Abs(dx) < Math.Abs(dy) * 0.14)
                {
                    double midX = (pA.X + pB.X) * 0.5;
                    pA = pA with { X = pA.X + (midX - pA.X) * snapBlend };
                    pB = pB with { X = pB.X + (midX - pB.X) * snapBlend };
                    result[start] = pA;
                    result[end] = pB;
                }
            }

            double total = end - start;
            for (int k = start + 1; k < end; k++)
            {
                double t = (k - start) / total;
                double lineX = pA.X + (pB.X - pA.X) * t;
                double lineY = pA.Y + (pB.Y - pA.Y) * t;
                result[k] = result[k] with
                {
                    X = result[k].X + (lineX - result[k].X) * strength,
                    Y = result[k].Y + (lineY - result[k].Y) * strength
                };
            }
        }
        return result;
    }

    private static List<InkPoint> HarmonizeClosedLoop(List<InkPoint> pts, double strength)
    {
        if (pts.Count < 10) return pts;

        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X);
        double minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        double w = maxX - minX, h = maxY - minY;
        double diag = Math.Sqrt(w * w + h * h);
        if (diag < 12.0) return pts;

        // Only harmonize genuine closed/semi-closed ovals (like o, a, e, 0)
        if (pts[0].DistanceTo(pts[^1]) > diag * 0.36) return pts;

        double cx = (minX + maxX) * 0.5;
        double cy = (minY + maxY) * 0.5;
        double rx = Math.Max(3.0, w * 0.5);
        double ry = Math.Max(3.0, h * 0.5);

        // Verify points mostly wrap around the perimeter (not a straight back-and-forth line)
        double meanRadialRatio = pts.Average(p => Math.Sqrt(Math.Pow((p.X - cx) / rx, 2) + Math.Pow((p.Y - cy) / ry, 2)));
        if (meanRadialRatio < 0.72 || meanRadialRatio > 1.25) return pts;

        var result = new List<InkPoint>(pts.Count);
        foreach (var p in pts)
        {
            double ang = Math.Atan2((p.Y - cy) / ry, (p.X - cx) / rx);
            double ex = cx + rx * Math.Cos(ang);
            double ey = cy + ry * Math.Sin(ang);
            result.Add(p with
            {
                X = p.X + (ex - p.X) * strength,
                Y = p.Y + (ey - p.Y) * strength
            });
        }
        return result;
    }

    /// <summary>
    /// Shapes stroke thickness/pressure gracefully: calligraphic thick-down/thin-up modulation for script beauty,
    /// or uniform crisp typographic weight for typed-like neatness.
    /// </summary>
    public static void ApplyPressureHarmony(StrokeData stroke, bool calligraphicTaper, double strength)
    {
        if (stroke.Points.Count < 2) return;
        int n = stroke.Points.Count;

        if (!calligraphicTaper)
        {
            // Typographic uniform weight
            float targetP = 0.54f;
            for (int i = 0; i < n; i++)
            {
                var p = stroke.Points[i];
                stroke.Points[i] = p with { Pressure = (float)(p.Pressure + (targetP - p.Pressure) * strength) };
            }
            return;
        }

        // Calligraphic harmony: fuller on downward strokes, lighter on upward/entry/exit tails
        for (int i = 0; i < n; i++)
        {
            var prev = stroke.Points[Math.Max(0, i - 1)];
            var next = stroke.Points[Math.Min(n - 1, i + 1)];
            double dx = next.X - prev.X;
            double dy = next.Y - prev.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            double downRatio = len > 0.2 ? Math.Clamp(dy / len, -1.0, 1.0) : 0;

            // Downward stroke -> ~0.78 pressure; upward stroke -> ~0.36 pressure
            double target = 0.54 + downRatio * 0.24;

            // Gentle entry/exit nib taper on first/last 15% of stroke
            double edgeRatio = Math.Min((double)i / Math.Max(1, n - 1), (double)(n - 1 - i) / Math.Max(1, n - 1));
            if (edgeRatio < 0.14)
                target *= (0.72 + (edgeRatio / 0.14) * 0.28);

            var cur = stroke.Points[i];
            stroke.Points[i] = cur with
            {
                Pressure = (float)Math.Clamp(cur.Pressure + (target - cur.Pressure) * strength, 0.22, 0.92)
            };
        }
    }

    private static bool[] DetectCusps(IReadOnlyList<InkPoint> pts, double cuspAngleDegrees)
    {
        var flags = new bool[pts.Count];
        flags[0] = true;
        flags[^1] = true;
        double cosThreshold = Math.Cos(cuspAngleDegrees * Math.PI / 180.0);

        for (int i = 1; i < pts.Count - 1; i++)
        {
            double ax = pts[i].X - pts[i - 1].X;
            double ay = pts[i].Y - pts[i - 1].Y;
            double bx = pts[i + 1].X - pts[i].X;
            double by = pts[i + 1].Y - pts[i].Y;
            double la = Math.Sqrt(ax * ax + ay * ay);
            double lb = Math.Sqrt(bx * bx + by * by);
            if (la < 0.2 || lb < 0.2) continue;

            double dot = (ax * bx + ay * by) / (la * lb);
            if (dot < cosThreshold)
                flags[i] = true;
        }
        return flags;
    }

    private static List<InkPoint> ResampleUniform(IReadOnlyList<InkPoint> pts, double step)
    {
        if (pts.Count <= 2) return pts.ToList();
        var result = new List<InkPoint> { pts[0] };
        double accumulated = 0;

        var prev = pts[0];
        for (int i = 1; i < pts.Count; i++)
        {
            var curr = pts[i];
            double segLen = prev.DistanceTo(curr);
            if (segLen < 1e-4) continue;

            while (accumulated + segLen >= step)
            {
                double t = (step - accumulated) / segLen;
                var np = new InkPoint(
                    prev.X + (curr.X - prev.X) * t,
                    prev.Y + (curr.Y - prev.Y) * t,
                    (float)(prev.Pressure + (curr.Pressure - prev.Pressure) * t),
                    prev.TiltX, prev.TiltY,
                    prev.TimestampMs + (curr.TimestampMs - prev.TimestampMs) * t);
                result.Add(np);
                prev = np;
                segLen = prev.DistanceTo(curr);
                accumulated = 0;
            }
            accumulated += segLen;
            prev = curr;
        }

        if (result[^1].DistanceTo(pts[^1]) > 0.3)
            result.Add(pts[^1]);
        return result;
    }

    /// <summary>
    /// Applies baseline leveling, slant correction, height normalization, and Vietnamese diacritic centering/lift
    /// to a single GlyphCluster (keeping attached Vietnamese diacritics synchronized with their host glyph).
    /// </summary>
    public static void TransformGlyphCluster(
        HandwritingGlyphCluster cluster,
        HandwritingLine line,
        double targetBaselineY,
        double targetSlantRad,
        double baselineStrength,
        double slantStrength,
        double heightStrength,
        double horizontalSpreadScale,
        double diacriticClearanceBoost,
        double diacriticCenterStrength = 0.0)
    {
        cluster.RecomputeBounds();
        var baseBox = cluster.BaseBounds;
        if (baseBox.IsEmpty) return;

        double currentBaselineAtGlyph = line.BaselineYAt(baseBox.CenterX);
        double anchorY = baseBox.Bottom;
        bool isDescender = (anchorY - currentBaselineAtGlyph) > line.MedianXHeight * 0.25;
        double desiredBaselineShift = isDescender
            ? (targetBaselineY - currentBaselineAtGlyph)
            : (targetBaselineY - anchorY);

        double dyShift = desiredBaselineShift * baselineStrength;

        double glyphSlant = EstimateGlyphSlant(cluster, line.MedianSlantRad);
        double deltaSlant = (targetSlantRad - glyphSlant) * slantStrength;
        double shearTan = Math.Tan(Math.Clamp(deltaSlant, -0.40, 0.40));

        bool isTall = baseBox.Height > line.MedianXHeight * 1.42;
        double targetH = isTall ? line.MedianXHeight * 1.55 : line.MedianXHeight;
        double hScale = baseBox.Height > 6.0
            ? 1.0 + ((targetH / baseBox.Height) - 1.0) * Math.Clamp(heightStrength * 0.92, 0.0, 0.95)
            : 1.0;
        hScale = Math.Clamp(hScale, 0.65, 1.45);

        double pivotX = baseBox.CenterX;
        double pivotY = baseBox.Bottom;

        foreach (var s in cluster.BaseStrokes)
        {
            ApplyTransformToStroke(s, pivotX, pivotY, horizontalSpreadScale, hScale, shearTan, 0, dyShift);
        }

        cluster.RecomputeBounds();
        var newBaseBox = cluster.BaseBounds;

        foreach (var d in cluster.DiacriticStrokes)
        {
            double extraDiacriticY = 0;
            if (diacriticClearanceBoost > 0.01)
            {
                if (d.Bounds.CenterY < baseBox.Y + baseBox.Height * 0.3)
                    extraDiacriticY = -line.MedianXHeight * 0.12 * diacriticClearanceBoost;
                else if (d.Bounds.CenterY > baseBox.Bottom - baseBox.Height * 0.15)
                    extraDiacriticY = line.MedianXHeight * 0.10 * diacriticClearanceBoost;
            }

            ApplyTransformToStroke(d, pivotX, pivotY, horizontalSpreadScale, hScale, shearTan, 0, dyShift + extraDiacriticY);

            // Gently align floating Vietnamese diacritics toward the visual center of their host letter
            if (diacriticCenterStrength > 0.05)
            {
                var db = d.Bounds;
                double targetX = newBaseBox.CenterX - Math.Tan(targetSlantRad) * (newBaseBox.Bottom - db.CenterY) * 0.45;
                double dxCenter = (targetX - db.CenterX) * diacriticCenterStrength * 0.55;
                if (Math.Abs(dxCenter) > 0.2)
                    d.Translate(dxCenter, 0);
            }
        }

        cluster.RecomputeBounds();
    }

    private static void ApplyTransformToStroke(
        StrokeData stroke,
        double pivotX,
        double pivotY,
        double scaleX,
        double scaleY,
        double shearTan,
        double dxShift,
        double dyShift)
    {
        for (int i = 0; i < stroke.Points.Count; i++)
        {
            var p = stroke.Points[i];
            double rx = (p.X - pivotX) * scaleX;
            double ry = (p.Y - pivotY) * scaleY;
            double shearedX = rx - ry * shearTan;
            stroke.Points[i] = p with
            {
                X = pivotX + shearedX + dxShift,
                Y = pivotY + ry + dyShift
            };
        }
    }

    private static double EstimateGlyphSlant(HandwritingGlyphCluster cluster, double fallbackSlant)
    {
        var vals = new List<double>();
        foreach (var s in cluster.BaseStrokes)
        {
            for (int i = 1; i < s.Points.Count; i++)
            {
                double dx = s.Points[i].X - s.Points[i - 1].X;
                double dy = s.Points[i].Y - s.Points[i - 1].Y;
                if (Math.Abs(dy) > Math.Abs(dx) * 1.15 && Math.Abs(dy) > 2.0)
                {
                    if (dy < 0) { dx = -dx; dy = -dy; }
                    vals.Add(Math.Clamp(Math.Atan2(dx, dy), -0.45, 0.45));
                }
            }
        }
        if (vals.Count == 0) return fallbackSlant;
        vals.Sort();
        return vals[vals.Count / 2];
    }
}
