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

            var (text, engineName, isFallback) = await RecognizeSingleLineAsync(lineStrokes);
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

    private async Task<(string Text, string EngineName, bool IsFallback)> RecognizeSingleLineAsync(IReadOnlyList<StrokeData> valid)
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

                var strokeContainer = BuildNormalizedInkStrokeContainer(valid);
                var results = await container.RecognizeAsync(strokeContainer, InkRecognitionTarget.All);
                if (results != null && results.Count > 0)
                {
                    var words = results
                        .Select(r => r.GetTextCandidates().FirstOrDefault() ?? string.Empty)
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .ToList();
                    string combined = CleanWordJoin(words);
                    if (!string.IsNullOrEmpty(combined))
                        return (NormalizeVietnameseText(combined), chosen.Name, false);
                }
            }
        }
        catch
        {
            // Fallback below if running without Windows Ink runtime / COM support
        }

        return (RecognizeOfflineFallback(valid), "Fallback hình học (thiếu gói nhận dạng Windows Ink)", true);
    }

    public static InkStrokeContainer BuildNormalizedInkStrokeContainer(IReadOnlyList<StrokeData> strokes)
    {
        var valid = strokes.Where(s => s.Points.Count > 0).ToList();
        var strokeContainer = new InkStrokeContainer();
        var builder = new InkStrokeBuilder();
        var attr = new InkDrawingAttributes
        {
            Size = new Size(2.5, 2.5),
            FitToCurve = true,
            IgnorePressure = false
        };
        builder.SetDefaultDrawingAttributes(attr);

        if (valid.Count == 0) return strokeContainer;

        WorldRect union = WorldRect.Empty;
        foreach (var s in valid) union = WorldRect.Union(union, s.Bounds);

        // Compute characteristic character body height so strokes normalize cleanly to ~72 DIPs (96 DPI standard)
        var bodyHeights = valid
            .Select(s => s.Bounds.Height)
            .Where(h => h >= 10.0)
            .OrderBy(h => h)
            .ToList();
        double refHeight = bodyHeights.Count > 0
            ? bodyHeights[(int)(bodyHeights.Count * 0.70)]
            : Math.Max(12.0, valid.Max(s => s.Bounds.Height));
        double scale = Math.Clamp(72.0 / Math.Max(12.0, refHeight), 0.35, 4.0);

        const double margin = 48.0;
        double offsetX = union.IsEmpty ? 0 : union.X;
        double offsetY = union.IsEmpty ? 0 : union.Y;

        foreach (var s in valid)
        {
            var pts = new List<Windows.UI.Input.Inking.InkPoint>(s.Points.Count * 2);
            double prevX = double.NaN, prevY = double.NaN;

            foreach (var p in s.Points)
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

                // Densify sparse mouse/touchpad segments (> 10 DIPs) for cleaner neural curvature tracking
                if (dist > 10.0)
                {
                    int sub = Math.Min(16, (int)Math.Ceiling(dist / 6.0));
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
            }
        }

        return strokeContainer;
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
