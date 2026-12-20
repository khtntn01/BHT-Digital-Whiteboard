using BHT.Core.Models;

namespace BHT.AI.Handwriting;

public sealed class HandwritingGlyphCluster
{
    public List<StrokeData> BaseStrokes { get; } = new();
    public List<StrokeData> DiacriticStrokes { get; } = new();
    public IEnumerable<StrokeData> AllStrokes => BaseStrokes.Concat(DiacriticStrokes);

    public WorldRect BaseBounds { get; private set; }
    public WorldRect TotalBounds { get; private set; }

    public void RecomputeBounds()
    {
        BaseBounds = WorldRect.Empty;
        foreach (var s in BaseStrokes)
            BaseBounds = WorldRect.Union(BaseBounds, s.Bounds);

        TotalBounds = BaseBounds;
        foreach (var d in DiacriticStrokes)
            TotalBounds = WorldRect.Union(TotalBounds, d.Bounds);
    }
}

public sealed class HandwritingWord
{
    public List<HandwritingGlyphCluster> Glyphs { get; } = new();
    public WorldRect Bounds
    {
        get
        {
            var r = WorldRect.Empty;
            foreach (var g in Glyphs) r = WorldRect.Union(r, g.TotalBounds);
            return r;
        }
    }
}

public sealed class HandwritingLine
{
    public List<HandwritingWord> Words { get; } = new();
    public double BaselineSlope { get; set; }
    public double BaselineIntercept { get; set; }
    public double MedianXHeight { get; set; } = 32.0;
    public double MedianSlantRad { get; set; }
    public double MedianCharWidth { get; set; } = 22.0;
    public double MedianCharGap { get; set; } = 7.0;

    public double BaselineYAt(double x) => BaselineSlope * x + BaselineIntercept;
}

public static class StrokeGroupingEngine
{
    public static List<HandwritingLine> GroupIntoLinesWordsAndGlyphs(IReadOnlyList<StrokeData> strokes)
    {
        var valid = strokes.Where(s => s.Points.Count > 0).ToList();
        if (valid.Count == 0) return new List<HandwritingLine>();

        // 1. Estimate reference character body height (70th percentile avoids skewing by small accents/dots)
        var heights = valid.Select(s => s.Bounds.Height).OrderBy(h => h).ToList();
        double refHeight = Math.Max(14.0, heights[(int)(heights.Count * 0.70)]);
        double lineBandThreshold = Math.Max(26.0, refHeight * 1.15);

        // 2. Separate small candidate diacritics/dots globally so tilted sentences don't peel off accents into false lines
        var primaryStrokes = new List<StrokeData>();
        var smallStrokes = new List<StrokeData>();
        foreach (var s in valid)
        {
            var b = s.Bounds;
            if (valid.Count > 1 && b.Height < refHeight * 0.48 && b.Width < refHeight * 0.95)
                smallStrokes.Add(s);
            else
                primaryStrokes.Add(s);
        }
        if (primaryStrokes.Count == 0)
        {
            primaryStrokes.AddRange(smallStrokes);
            smallStrokes.Clear();
        }

        // 3. Group primary strokes left-to-right into lines using local nearest-rightmost-anchor continuity
        // This handles even strongly tilted lines (10-20 degrees) cleanly!
        var orderedLeftToRight = primaryStrokes.OrderBy(s => s.Bounds.X).ToList();
        var rawLines = new List<List<StrokeData>>();

        foreach (var s in orderedLeftToRight)
        {
            var sb = s.Bounds;
            List<StrokeData>? bestLine = null;
            double bestDist = double.MaxValue;

            foreach (var line in rawLines)
            {
                // Compare against the rightmost strokes in the line (within recent X neighborhood) so tilted lines stay unified
                var localAnchorStrokes = line.Where(ls => Math.Abs(ls.Bounds.CenterX - sb.CenterX) < refHeight * 6.0).ToList();
                if (localAnchorStrokes.Count == 0)
                    localAnchorStrokes = line.Skip(Math.Max(0, line.Count - 3)).ToList();

                double localY = localAnchorStrokes.Average(ls => ls.Bounds.CenterY);
                double dist = Math.Abs(sb.CenterY - localY);

                // Also verify vertical overlap or band proximity
                if (dist < lineBandThreshold && dist < bestDist)
                {
                    bestDist = dist;
                    bestLine = line;
                }
            }

            if (bestLine != null) bestLine.Add(s);
            else rawLines.Add(new List<StrokeData> { s });
        }

        // 4. Route each small diacritic/dot stroke to the line & host glyph closest horizontally & vertically
        var lineDiacritics = rawLines.Select(_ => new List<StrokeData>()).ToList();
        var orphanSmall = new List<StrokeData>();

        foreach (var d in smallStrokes)
        {
            var db = d.Bounds;
            int bestLineIdx = -1;
            double bestScore = double.MaxValue;

            for (int li = 0; li < rawLines.Count; li++)
            {
                foreach (var host in rawLines[li])
                {
                    var hb = host.Bounds;
                    bool horizNear = db.Right >= hb.X - refHeight * 0.4 &&
                                     db.X <= hb.Right + refHeight * 0.4;
                    double dy = Math.Abs(db.CenterY - hb.CenterY);
                    if (horizNear && dy < refHeight * 1.45)
                    {
                        double score = Math.Abs(db.CenterX - hb.CenterX) + dy * 0.5;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestLineIdx = li;
                        }
                    }
                }
            }

            if (bestLineIdx >= 0) lineDiacritics[bestLineIdx].Add(d);
            else orphanSmall.Add(d);
        }

        if (orphanSmall.Count > 0)
        {
            foreach (var os in orphanSmall)
            {
                // Group isolated punctuation into nearest Y line or standalone line
                int nearest = -1;
                double minDy = double.MaxValue;
                for (int li = 0; li < rawLines.Count; li++)
                {
                    double dy = Math.Abs(os.Bounds.CenterY - rawLines[li].Average(x => x.Bounds.CenterY));
                    if (dy < lineBandThreshold && dy < minDy)
                    {
                        minDy = dy;
                        nearest = li;
                    }
                }
                if (nearest >= 0) rawLines[nearest].Add(os);
                else
                {
                    rawLines.Add(new List<StrokeData> { os });
                    lineDiacritics.Add(new List<StrokeData>());
                }
            }
        }

        var result = new List<HandwritingLine>();
        for (int li = 0; li < rawLines.Count; li++)
        {
            var line = BuildLineClusters(rawLines[li], lineDiacritics[li], refHeight);
            if (line.Words.Count > 0) result.Add(line);
        }

        result.Sort((a, b) =>
        {
            double ay = a.Words.First().Bounds.CenterY;
            double by = b.Words.First().Bounds.CenterY;
            return ay.CompareTo(by);
        });
        return result;
    }

    private static HandwritingLine BuildLineClusters(
        List<StrokeData> primaryStrokes,
        List<StrokeData> diacriticCandidates,
        double refHeight)
    {
        var sorted = primaryStrokes.OrderBy(s => s.Bounds.X).ToList();

        // Merge overlapping/intersecting primary strokes into GlyphClusters (e.g., 't', 'x', 'k', 'A', 'H', 'đ')
        var clusters = new List<HandwritingGlyphCluster>();
        foreach (var s in sorted)
        {
            var sb = s.Bounds;
            HandwritingGlyphCluster? overlapping = null;
            foreach (var c in clusters)
            {
                double xOverlap = Math.Min(c.BaseBounds.Right, sb.Right) - Math.Max(c.BaseBounds.X, sb.X);
                double minW = Math.Min(c.BaseBounds.Width, sb.Width);
                if (xOverlap > minW * 0.35 && c.BaseBounds.Inflate(6).Intersects(sb))
                {
                    overlapping = c;
                    break;
                }
            }

            if (overlapping != null)
            {
                overlapping.BaseStrokes.Add(s);
                overlapping.RecomputeBounds();
            }
            else
            {
                var c = new HandwritingGlyphCluster();
                c.BaseStrokes.Add(s);
                c.RecomputeBounds();
                clusters.Add(c);
            }
        }

        // Attach Vietnamese diacritics to their nearest host GlyphCluster
        foreach (var d in diacriticCandidates)
        {
            var db = d.Bounds;
            HandwritingGlyphCluster? host = null;
            double bestScore = double.MaxValue;

            foreach (var c in clusters)
            {
                double dx = Math.Abs(db.CenterX - c.BaseBounds.CenterX);
                bool horizNear = db.Right >= c.BaseBounds.X - refHeight * 0.4 &&
                                 db.X <= c.BaseBounds.Right + refHeight * 0.4;
                if (horizNear && dx < bestScore)
                {
                    bestScore = dx;
                    host = c;
                }
            }

            if (host != null)
            {
                host.DiacriticStrokes.Add(d);
                host.RecomputeBounds();
            }
            else
            {
                var c = new HandwritingGlyphCluster();
                c.BaseStrokes.Add(d);
                c.RecomputeBounds();
                clusters.Add(c);
            }
        }

        clusters.Sort((a, b) => a.BaseBounds.X.CompareTo(b.BaseBounds.X));

        // Segment clusters into Words using adaptive horizontal gap threshold
        var widths = clusters.Select(c => c.BaseBounds.Width).Where(w => w > 4).OrderBy(w => w).ToList();
        double medianW = widths.Count > 0 ? widths[widths.Count / 2] : 20.0;
        double wordGapThreshold = Math.Max(18.0, Math.Max(medianW * 1.15, refHeight * 0.72));

        var line = new HandwritingLine { MedianCharWidth = medianW };
        var currentWord = new HandwritingWord();
        foreach (var cluster in clusters)
        {
            if (currentWord.Glyphs.Count > 0)
            {
                var prev = currentWord.Glyphs[^1];
                double gap = cluster.BaseBounds.X - prev.BaseBounds.Right;
                if (gap > wordGapThreshold)
                {
                    line.Words.Add(currentWord);
                    currentWord = new HandwritingWord();
                }
            }
            currentWord.Glyphs.Add(cluster);
        }
        if (currentWord.Glyphs.Count > 0)
            line.Words.Add(currentWord);

        ComputeLineGeometry(line);
        return line;
    }

    private static void ComputeLineGeometry(HandwritingLine line)
    {
        var allGlyphs = line.Words.SelectMany(w => w.Glyphs).ToList();
        if (allGlyphs.Count == 0) return;

        var baseHeights = allGlyphs.Select(g => g.BaseBounds.Height).OrderBy(h => h).ToList();
        line.MedianXHeight = Math.Max(12.0, baseHeights[baseHeights.Count / 2]);

        var anchors = allGlyphs
            .Where(g => g.BaseBounds.Height >= line.MedianXHeight * 0.45)
            .Select(g => (X: g.BaseBounds.CenterX, Y: g.BaseBounds.Bottom))
            .ToList();
        if (anchors.Count == 0)
            anchors = allGlyphs.Select(g => (X: g.BaseBounds.CenterX, Y: g.BaseBounds.Bottom)).ToList();

        if (anchors.Count >= 2)
        {
            double meanX = anchors.Average(a => a.X);
            double meanY = anchors.Average(a => a.Y);
            double num = 0, den = 0;
            foreach (var (x, y) in anchors)
            {
                num += (x - meanX) * (y - meanY);
                den += (x - meanX) * (x - meanX);
            }
            double slope = den > 1e-4 ? Math.Clamp(num / den, -0.35, 0.35) : 0;
            line.BaselineSlope = slope;
            line.BaselineIntercept = meanY - slope * meanX;
        }
        else
        {
            line.BaselineSlope = 0;
            line.BaselineIntercept = anchors[0].Y;
        }

        var slants = new List<double>();
        foreach (var g in allGlyphs)
        {
            foreach (var s in g.BaseStrokes)
            {
                for (int i = 1; i < s.Points.Count; i++)
                {
                    double dx = s.Points[i].X - s.Points[i - 1].X;
                    double dy = s.Points[i].Y - s.Points[i - 1].Y;
                    if (Math.Abs(dy) > Math.Abs(dx) * 1.1 && Math.Abs(dy) > 2.0)
                    {
                        if (dy < 0) { dx = -dx; dy = -dy; }
                        slants.Add(Math.Clamp(Math.Atan2(dx, dy), -0.45, 0.45));
                    }
                }
            }
        }
        if (slants.Count > 0)
        {
            slants.Sort();
            line.MedianSlantRad = slants[slants.Count / 2];
        }

        var gaps = new List<double>();
        foreach (var w in line.Words)
        {
            for (int i = 1; i < w.Glyphs.Count; i++)
            {
                double g = w.Glyphs[i].BaseBounds.X - w.Glyphs[i - 1].BaseBounds.Right;
                if (g >= -4 && g <= line.MedianCharWidth * 1.2)
                    gaps.Add(Math.Max(2.0, g));
            }
        }
        if (gaps.Count > 0)
        {
            gaps.Sort();
            line.MedianCharGap = gaps[gaps.Count / 2];
        }
    }
}
