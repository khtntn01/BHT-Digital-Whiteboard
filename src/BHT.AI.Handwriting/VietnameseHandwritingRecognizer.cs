using System.Numerics;
using System.Text;
using Windows.Foundation;
using Windows.UI.Input.Inking;
using BHT.Core.Models;

namespace BHT.AI.Handwriting;

public sealed record RecognizedLinesResult(
    List<string> Lines,
    double LeftAnchorX,
    double TopAnchorY,
    double MedianLineHeight)
{
    public string FullText => string.Join(Environment.NewLine, Lines);
}

public sealed class VietnameseHandwritingRecognizer
{
    public async Task<RecognizedLinesResult> RecognizeLinesAsync(IReadOnlyList<StrokeData> strokes)
    {
        var valid = strokes.Where(s => s.Points.Count > 0).ToList();
        if (valid.Count == 0)
            return new RecognizedLinesResult(new List<string>(), 100, 100, 32);

        var groupedLines = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(valid);
        if (groupedLines.Count == 0)
            return new RecognizedLinesResult(new List<string>(), 100, 100, 32);

        double leftX = groupedLines.Min(l => l.Words.First().Bounds.X);
        double topY = groupedLines.First().Words.Min(w => w.Bounds.Y);
        double medianH = Math.Max(22, groupedLines.Average(l => l.MedianXHeight) * 1.45);

        var lineTexts = new List<string>(groupedLines.Count);
        foreach (var line in groupedLines)
        {
            var lineStrokes = line.Words.SelectMany(w => w.Glyphs).SelectMany(g => g.AllStrokes).ToList();
            string text = await RecognizeSingleLineAsync(lineStrokes);
            if (!string.IsNullOrWhiteSpace(text))
                lineTexts.Add(text.Trim());
        }

        return new RecognizedLinesResult(lineTexts, leftX, topY, medianH);
    }

    /// <summary>
    /// Recognizes handwritten strokes into Unicode Vietnamese text using Windows Ink native Recognizer
    /// (with graceful geometric fallback if Windows Handwriting pack is unavailable).
    /// </summary>
    public async Task<string> RecognizeAsync(IReadOnlyList<StrokeData> strokes)
    {
        var res = await RecognizeLinesAsync(strokes);
        return res.FullText;
    }

    private async Task<string> RecognizeSingleLineAsync(IReadOnlyList<StrokeData> valid)
    {
        if (valid.Count == 0) return string.Empty;

        try
        {
            var container = new InkRecognizerContainer();
            var recognizers = container.GetRecognizers();
            if (recognizers.Count > 0)
            {
                // Prefer Vietnamese recognizer ("vi") if installed, otherwise English/Latin + diacritic hints
                var viRec = recognizers.FirstOrDefault(r =>
                    r.Name.Contains("Vietnam", StringComparison.OrdinalIgnoreCase) ||
                    r.Name.Contains("Tiếng Việt", StringComparison.OrdinalIgnoreCase) ||
                    r.Name.Contains("vi-VN", StringComparison.OrdinalIgnoreCase));
                if (viRec != null)
                    container.SetDefaultRecognizer(viRec);

                var strokeContainer = new InkStrokeContainer();
                var builder = new InkStrokeBuilder();

                foreach (var s in valid)
                {
                    var inkPts = s.Points.Select(p => new Windows.UI.Input.Inking.InkPoint(
                        new Point(p.X, p.Y), Math.Clamp(p.Pressure, 0.1f, 1.0f))).ToList();
                    if (inkPts.Count == 1)
                        inkPts.Add(new Windows.UI.Input.Inking.InkPoint(new Point(inkPts[0].Position.X + 0.5, inkPts[0].Position.Y + 0.5), 0.5f));

                    var winStroke = builder.CreateStrokeFromInkPoints(inkPts, Matrix3x2.Identity);
                    strokeContainer.AddStroke(winStroke);
                }

                var results = await container.RecognizeAsync(strokeContainer, InkRecognitionTarget.All);
                if (results != null && results.Count > 0)
                {
                    var words = results
                        .Select(r => r.GetTextCandidates().FirstOrDefault() ?? string.Empty)
                        .Where(t => !string.IsNullOrWhiteSpace(t));
                    string combined = string.Join(" ", words).Trim();
                    if (!string.IsNullOrEmpty(combined))
                        return NormalizeVietnameseText(combined);
                }
            }
        }
        catch
        {
            // Fallback below if running in headless test / unsupported COM state
        }

        return RecognizeOfflineFallback(valid);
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
        // Collapse repeated spaces on each line while preserving explicit newlines and Unicode FormC composed diacritics
        var rawLines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var clean = new List<string>(rawLines.Length);
        foreach (var line in rawLines)
        {
            string collapsed = System.Text.RegularExpressions.Regex.Replace(line.Trim(), @"\s{2,}", " ");
            clean.Add(collapsed.Normalize(NormalizationForm.FormC));
        }
        return string.Join(Environment.NewLine, clean).Trim();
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
