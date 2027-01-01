using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Foundation;
using Windows.UI.Input.Inking;
using BHT.Core.Models;

namespace BHT.AI.Handwriting;

public sealed record RecognizedLinesResult(
    List<string> Lines,
    double LeftAnchorX,
    double TopAnchorY,
    double MedianLineHeight,
    string EngineInfo = "Windows Ink",
    bool UsedFallback = false)
{
    public string FullText => string.Join(Environment.NewLine, Lines);
}

public sealed record WordDiacriticEvidence(int TopMarkCount, int BottomDotCount, int CrossbarCount);

public sealed class VietnameseHandwritingRecognizer
{
    public static bool IsVietnameseRecognizerName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string folded = FoldDiacritics(name).ToLowerInvariant();
        return folded.Contains("viet nam") ||
               folded.Contains("vietnam") ||
               folded.Contains("tieng viet") ||
               folded.Contains("vietnamese") ||
               folded.Contains("vi-vn") ||
               folded.Contains("vi_vn");
    }

    public async Task<RecognizedLinesResult> RecognizeLinesAsync(IReadOnlyList<StrokeData> strokes)
    {
        var valid = strokes.Where(s => s.Points.Count > 0).ToList();
        if (valid.Count == 0)
            return new RecognizedLinesResult(new List<string>(), 100, 100, 32, "Empty", false);

        var drawOrder = new Dictionary<Guid, int>(valid.Count);
        for (int i = 0; i < valid.Count; i++)
            drawOrder[valid[i].Id] = i;

        var groupedLines = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(valid);
        if (groupedLines.Count == 0)
            return new RecognizedLinesResult(new List<string>(), 100, 100, 32, "Empty", false);

        double leftX = groupedLines.Min(l => l.Words.First().Bounds.X);
        double topY = groupedLines.First().Words.Min(w => w.Bounds.Y);
        double medianH = Math.Max(22, groupedLines.Average(l => l.MedianXHeight) * 1.45);

        var lineTexts = new List<string>(groupedLines.Count);
        string? detectedEngine = null;
        bool usedFallback = false;

        foreach (var line in groupedLines)
        {
            // Keep ALL strokes belonging to the line sorted in their ORIGINAL chronological drawing order
            var lineStrokes = line.Words
                .SelectMany(w => w.Glyphs)
                .SelectMany(g => g.AllStrokes)
                .DistinctBy(s => s.Id)
                .OrderBy(s => drawOrder.TryGetValue(s.Id, out int idx) ? idx : int.MaxValue)
                .ToList();

            WorldRect lineBox = WorldRect.Empty;
            foreach (var s in lineStrokes) lineBox = WorldRect.Union(lineBox, s.Bounds);
            double deskewRad = 0;
            if (lineStrokes.Count >= 3 && lineBox.Width > Math.Max(30.0, lineBox.Height * 1.4) && Math.Abs(line.BaselineSlope) > 0.02)
                deskewRad = Math.Clamp(-Math.Atan(line.BaselineSlope), -0.35, 0.35);

            var (text, engineName, isFallback) = await RecognizeSingleLineAsync(lineStrokes, deskewRad);
            detectedEngine ??= engineName;
            if (isFallback) usedFallback = true;
            if (!string.IsNullOrWhiteSpace(text))
                lineTexts.Add(text.Trim());
        }

        return new RecognizedLinesResult(
            lineTexts,
            leftX,
            topY,
            medianH,
            detectedEngine ?? "Windows Ink",
            usedFallback);
    }

    /// <summary>
    /// Recognizes handwritten strokes into Unicode Vietnamese text using Windows Ink native Recognizer
    /// (selecting "Microsoft bộ nhận dạng chữ viết tay Việt Nam" reliably + normalizing coordinates & stroke order).
    /// </summary>
    public async Task<string> RecognizeAsync(IReadOnlyList<StrokeData> strokes)
    {
        var res = await RecognizeLinesAsync(strokes);
        return res.FullText;
    }

    private async Task<(string Text, string EngineName, bool IsFallback)> RecognizeSingleLineAsync(
        IReadOnlyList<StrokeData> valid,
        double deskewRadians = 0)
    {
        if (valid.Count == 0) return (string.Empty, "Empty", false);

        try
        {
            var container = new InkRecognizerContainer();
            var recognizers = container.GetRecognizers();
            if (recognizers.Count > 0)
            {
                var viRec = recognizers.FirstOrDefault(r => IsVietnameseRecognizerName(r.Name));
                var chosen = viRec ?? recognizers[0];
                container.SetDefaultRecognizer(chosen);

                var (strokeContainer, sourceMap) = BuildNormalizedInkStrokeContainerWithMap(valid, deskewRadians);
                var results = await container.RecognizeAsync(strokeContainer, InkRecognitionTarget.All);
                if (results != null && results.Count > 0)
                {
                    var winStrokes = strokeContainer.GetStrokes().ToList();
                    var words = new List<string>(results.Count);
                    foreach (var r in results)
                    {
                        var cands = r.GetTextCandidates();
                        if (cands == null || cands.Count == 0) continue;

                        var matchedSourceStrokes = new List<StrokeData>();
                        foreach (var rs in r.GetStrokes())
                        {
                            int idx = -1;
                            for (int i = 0; i < winStrokes.Count; i++)
                            {
                                if (ReferenceEquals(winStrokes[i], rs) || winStrokes[i].Id == rs.Id)
                                {
                                    idx = i;
                                    break;
                                }
                            }
                            if (idx >= 0 && idx < sourceMap.Count)
                                matchedSourceStrokes.Add(sourceMap[idx]);
                        }

                        var evidence = ComputeWordDiacriticEvidence(matchedSourceStrokes);
                        string best = SelectBestVietnameseCandidate(cands, evidence);
                        if (!string.IsNullOrWhiteSpace(best))
                            words.Add(best);
                    }
                    string combined = CleanWordJoin(words);
                    if (!string.IsNullOrEmpty(combined))
                        return (NormalizeVietnameseText(combined), $"{chosen.Name} + Diacritic AI", false);
                }
            }
        }
        catch
        {
            // Fallback below if running without Windows Ink runtime / COM support
        }

        return (RecognizeOfflineFallback(valid), "Fallback hình học (thiếu gói nhận dạng Windows Ink)", true);
    }

    public static InkStrokeContainer BuildNormalizedInkStrokeContainer(
        IReadOnlyList<StrokeData> strokes,
        double deskewRadians = 0)
        => BuildNormalizedInkStrokeContainerWithMap(strokes, deskewRadians).Container;

    private static (InkStrokeContainer Container, List<StrokeData> SourceMap) BuildNormalizedInkStrokeContainerWithMap(
        IReadOnlyList<StrokeData> strokes,
        double deskewRadians = 0)
    {
        var valid = strokes.Where(s => s.Points.Count > 0).ToList();
        var strokeContainer = new InkStrokeContainer();
        var sourceMap = new List<StrokeData>();
        var builder = new InkStrokeBuilder();
        var attr = new InkDrawingAttributes
        {
            Size = new Size(2.5, 2.5),
            FitToCurve = true,
            IgnorePressure = false
        };
        builder.SetDefaultDrawingAttributes(attr);

        if (valid.Count == 0) return (strokeContainer, sourceMap);

        WorldRect rawUnion = WorldRect.Empty;
        foreach (var s in valid) rawUnion = WorldRect.Union(rawUnion, s.Bounds);
        double pivotX = rawUnion.IsEmpty ? 0 : rawUnion.CenterX;
        double pivotY = rawUnion.IsEmpty ? 0 : rawUnion.CenterY;
        bool doDeskew = Math.Abs(deskewRadians) > 0.008;
        double cosA = doDeskew ? Math.Cos(deskewRadians) : 1.0;
        double sinA = doDeskew ? Math.Sin(deskewRadians) : 0.0;

        // Pre-transform points (optional baseline deskew) so scale/origin normalization sees horizontal text
        var transformed = new List<(StrokeData Source, List<BHT.Core.Models.InkPoint> Points, WorldRect Bounds)>(valid.Count);
        WorldRect union = WorldRect.Empty;
        foreach (var s in valid)
        {
            var tPts = new List<BHT.Core.Models.InkPoint>(s.Points.Count);
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var p in s.Points)
            {
                double x = p.X, y = p.Y;
                if (doDeskew)
                {
                    double dx = p.X - pivotX;
                    double dy = p.Y - pivotY;
                    x = pivotX + dx * cosA - dy * sinA;
                    y = pivotY + dx * sinA + dy * cosA;
                }
                tPts.Add(new BHT.Core.Models.InkPoint(x, y, p.Pressure, p.TiltX, p.TiltY, p.TimestampMs));
                if (x < minX) minX = x; if (y < minY) minY = y;
                if (x > maxX) maxX = x; if (y > maxY) maxY = y;
            }
            var b = new WorldRect(minX, minY, Math.Max(0, maxX - minX), Math.Max(0, maxY - minY));
            union = WorldRect.Union(union, b);
            transformed.Add((s, tPts, b));
        }

        // Compute characteristic character body height so strokes normalize cleanly to ~72 DIPs (96 DPI standard)
        var bodyHeights = transformed
            .Select(s => s.Bounds.Height)
            .Where(h => h >= 10.0)
            .OrderBy(h => h)
            .ToList();
        double refHeight = bodyHeights.Count > 0
            ? bodyHeights[(int)(bodyHeights.Count * 0.70)]
            : Math.Max(12.0, transformed.Max(s => s.Bounds.Height));
        double scale = Math.Clamp(72.0 / Math.Max(12.0, refHeight), 0.35, 4.0);

        const double margin = 48.0;
        double offsetX = union.IsEmpty ? 0 : union.X;
        double offsetY = union.IsEmpty ? 0 : union.Y;

        foreach (var item in transformed)
        {
            var rawPts = item.Points;
            // Gentle binomial smoothing [0.22, 0.56, 0.22] on longer strokes (reduces mouse staircase jitter without losing corners)
            List<BHT.Core.Models.InkPoint> cleanPts = rawPts;
            if (rawPts.Count >= 6 && Math.Max(item.Bounds.Width, item.Bounds.Height) * scale >= 12.0)
            {
                var sm = new List<BHT.Core.Models.InkPoint>(rawPts.Count) { rawPts[0] };
                for (int i = 1; i < rawPts.Count - 1; i++)
                {
                    double sx = 0.22 * rawPts[i - 1].X + 0.56 * rawPts[i].X + 0.22 * rawPts[i + 1].X;
                    double sy = 0.22 * rawPts[i - 1].Y + 0.56 * rawPts[i].Y + 0.22 * rawPts[i + 1].Y;
                    sm.Add(new BHT.Core.Models.InkPoint(sx, sy, rawPts[i].Pressure, rawPts[i].TiltX, rawPts[i].TiltY, rawPts[i].TimestampMs));
                }
                sm.Add(rawPts[^1]);
                cleanPts = sm;
            }

            var pts = new List<Windows.UI.Input.Inking.InkPoint>(cleanPts.Count * 2);
            double prevX = double.NaN, prevY = double.NaN;

            foreach (var p in cleanPts)
            {
                double nx = margin + (p.X - offsetX) * scale;
                double ny = margin + (p.Y - offsetY) * scale;
                float pressure = float.IsNaN(p.Pressure) ? 0.5f : Math.Clamp(p.Pressure, 0.15f, 1.0f);

                if (double.IsNaN(prevX))
                {
                    pts.Add(new Windows.UI.Input.Inking.InkPoint(new Point(nx, ny), pressure));
                    prevX = nx; prevY = ny;
                    continue;
                }

                double dist = Math.Sqrt((nx - prevX) * (nx - prevX) + (ny - prevY) * (ny - prevY));
                if (dist < 0.75) continue;

                // Densify sparse mouse/touchpad segments (> 9 DIPs) for cleaner curvature tracking
                if (dist > 9.0)
                {
                    int sub = Math.Min(16, (int)Math.Ceiling(dist / 5.5));
                    for (int k = 1; k < sub; k++)
                    {
                        double t = (double)k / sub;
                        pts.Add(new Windows.UI.Input.Inking.InkPoint(
                            new Point(prevX + (nx - prevX) * t, prevY + (ny - prevY) * t), pressure));
                    }
                }

                pts.Add(new Windows.UI.Input.Inking.InkPoint(new Point(nx, ny), pressure));
                prevX = nx; prevY = ny;
            }

            if (pts.Count == 1)
                pts.Add(new Windows.UI.Input.Inking.InkPoint(new Point(pts[0].Position.X + 1.0, pts[0].Position.Y + 1.0), 0.5f));

            if (pts.Count >= 2)
            {
                var winStroke = builder.CreateStrokeFromInkPoints(pts, Matrix3x2.Identity);
                strokeContainer.AddStroke(winStroke);
                sourceMap.Add(item.Source);
            }
        }

        return (strokeContainer, sourceMap);
    }

    public static WordDiacriticEvidence ComputeWordDiacriticEvidence(IReadOnlyList<StrokeData> wordStrokes)
    {
        if (wordStrokes.Count <= 1)
            return new WordDiacriticEvidence(0, 0, 0);

        var heights = wordStrokes.Select(s => s.Bounds.Height).OrderBy(h => h).ToList();
        double refH = Math.Max(14.0, heights[(int)(heights.Count * 0.70)]);

        var baseBounds = WorldRect.Empty;
        foreach (var s in wordStrokes)
        {
            if (s.Bounds.Height >= refH * 0.45 || s.Bounds.Width >= refH * 0.90)
                baseBounds = WorldRect.Union(baseBounds, s.Bounds);
        }
        if (baseBounds.IsEmpty)
        {
            foreach (var s in wordStrokes) baseBounds = WorldRect.Union(baseBounds, s.Bounds);
        }

        int topMarks = 0, bottomDots = 0, crossbars = 0;
        foreach (var s in wordStrokes)
        {
            var b = s.Bounds;
            bool isSmall = b.Height < refH * 0.48 && b.Width < refH * 0.95;
            if (!isSmall) continue;

            if (b.CenterY > baseBounds.Bottom - refH * 0.16 && b.Width < refH * 0.42 && b.Height < refH * 0.42)
                bottomDots++;
            else if (b.CenterY < baseBounds.Y + baseBounds.Height * 0.32)
                topMarks++;
            else if (b.Width > b.Height * 1.4 && b.CenterY <= baseBounds.Y + baseBounds.Height * 0.55)
                crossbars++;
        }

        return new WordDiacriticEvidence(topMarks, bottomDots, crossbars);
    }

    public static string SelectBestVietnameseCandidate(IReadOnlyList<string> candidates, WordDiacriticEvidence evidence)
    {
        if (candidates.Count == 0) return string.Empty;
        string primary = candidates[0]?.Trim() ?? string.Empty;
        if (candidates.Count == 1 || string.IsNullOrEmpty(primary))
            return primary;

        string primaryFolded = FoldDiacritics(primary).ToLowerInvariant();
        string best = primary;
        double bestScore = double.NegativeInfinity;

        int limit = Math.Min(6, candidates.Count);
        for (int rank = 0; rank < limit; rank++)
        {
            string? raw = candidates[rank]?.Trim();
            if (string.IsNullOrEmpty(raw)) continue;

            string folded = FoldDiacritics(raw).ToLowerInvariant();
            if (!string.Equals(folded, primaryFolded, StringComparison.Ordinal))
                continue;

            int candBottomDots = raw.Count(IsDotBelowVowel);
            int candCrossbars = raw.Count(c => c is 'đ' or 'Đ');
            int candDiacriticMarks = CountNonBaseDiacritics(raw);

            double score = -rank * 0.55;
            if (evidence.BottomDotCount > 0)
            {
                if (candBottomDots >= evidence.BottomDotCount) score += 1.25;
                else if (candBottomDots == 0) score -= 0.40;
            }
            if (evidence.TopMarkCount > 0)
            {
                if (candDiacriticMarks > 0) score += 0.85;
                else score -= 0.35;
            }
            if (evidence.CrossbarCount > 0 && candCrossbars > 0)
                score += 0.65;

            if (score > bestScore)
            {
                bestScore = score;
                best = raw;
            }
        }

        return best;
    }

    private static bool IsDotBelowVowel(char c) =>
        c is 'ạ' or 'Ạ' or 'ặ' or 'Ặ' or 'ậ' or 'Ậ' or
        'ẹ' or 'Ẹ' or 'ệ' or 'Ệ' or 'ị' or 'Ị' or
        'ọ' or 'Ọ' or 'ộ' or 'Ộ' or 'ợ' or 'Ợ' or
        'ụ' or 'Ụ' or 'ự' or 'Ự' or 'ỵ' or 'Ỵ';

    private static int CountNonBaseDiacritics(string text)
    {
        int count = 0;
        string d = text.Normalize(NormalizationForm.FormD);
        foreach (char c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                count++;
        }
        return count;
    }

    private static string CleanWordJoin(IReadOnlyList<string> words)
    {
        if (words.Count == 0) return string.Empty;
        string raw = string.Join(" ", words);
        raw = Regex.Replace(raw, @"\s+([,\.!?:;\)\]])", "$1");
        raw = Regex.Replace(raw, @"([\(\[])\s+", "$1");
        return raw.Trim();
    }

    public string RecognizeOfflineFallback(IReadOnlyList<StrokeData> strokes)
    {
        var lines = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(strokes);
        if (lines.Count == 0) return string.Empty;

        var lineTexts = new List<string>();
        foreach (var line in lines)
        {
            var wordStrings = new List<string>();
            foreach (var word in line.Words)
            {
                var chars = new List<char>();
                foreach (var glyph in word.Glyphs)
                {
                    chars.Add(ClassifyBasicGlyph(glyph));
                }
                wordStrings.Add(new string(chars.ToArray()));
            }
            lineTexts.Add(string.Join(" ", wordStrings));
        }
        return NormalizeVietnameseText(string.Join(Environment.NewLine, lineTexts));
    }

    public static string NormalizeVietnameseText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var rawLines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var clean = new List<string>(rawLines.Length);
        foreach (var line in rawLines)
        {
            string collapsed = Regex.Replace(line.Trim(), @"\s{2,}", " ");
            clean.Add(collapsed.Normalize(NormalizationForm.FormC));
        }
        return string.Join(Environment.NewLine, clean).Trim();
    }

    private static string FoldDiacritics(string s)
    {
        string d = s.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static char ClassifyBasicGlyph(HandwritingGlyphCluster glyph)
    {
        var b = glyph.BaseBounds;
        double aspect = b.Height > 1e-3 ? b.Width / b.Height : 1.0;
        int strokeCount = glyph.BaseStrokes.Count;
        bool hasTopDiacritic = glyph.DiacriticStrokes.Any(d => d.Bounds.CenterY < b.Y + b.Height * 0.25);
        bool hasDotBelow = glyph.DiacriticStrokes.Any(d => d.Bounds.CenterY > b.Bottom);

        if (strokeCount == 1 && aspect < 0.35)
            return hasTopDiacritic ? 'i' : 'l';

        if (strokeCount == 1 && IsClosedLoop(glyph.BaseStrokes[0]))
            return hasTopDiacritic ? 'ô' : 'o';

        if (hasTopDiacritic) return 'a';
        if (hasDotBelow) return 'ạ';
        return aspect > 1.1 ? 'm' : 'n';
    }

    private static bool IsClosedLoop(StrokeData stroke)
    {
        if (stroke.Points.Count < 6) return false;
        double d = stroke.Points[0].DistanceTo(stroke.Points[^1]);
        var b = stroke.Bounds;
        return d < Math.Max(b.Width, b.Height) * 0.45;
    }
}
