using BHT.Core.Models;

namespace BHT.AI.Handwriting;

public sealed record HandwritingQualityMetrics(
    double BaselineTiltDegrees,
    double HeightVarianceRatio,
    double SpacingRegularityScore,
    int LineCount,
    int WordCount,
    int DiacriticsPreservedCount);

public sealed class BeautifyResult
{
    public BeautifyMode Mode { get; init; }
    public double Intensity { get; init; }
    public List<StrokeData> OriginalStrokes { get; init; } = new();
    public List<StrokeData> BeautifiedStrokes { get; init; } = new();
    public string? RecognizedText { get; init; }
    public List<string> RecognizedLines { get; init; } = new();
    public double AnchorLeftX { get; init; }
    public double AnchorTopY { get; init; }
    public double SuggestedFontSize { get; init; } = 26;
    public string EngineInfo { get; init; } = "Windows Ink";
    public HandwritingQualityMetrics MetricsBefore { get; init; } = new(0, 0, 1, 0, 0, 0);
    public HandwritingQualityMetrics MetricsAfter { get; init; } = new(0, 0, 1, 0, 0, 0);
}

public sealed class HandwritingBeautifierService
{
    private readonly VietnameseHandwritingRecognizer _recognizer = new();

    public async Task<BeautifyResult> BeautifyAsync(
        IReadOnlyList<StrokeData> inputStrokes,
        BeautifyMode mode,
        double intensity = 0.75,
        Func<IReadOnlyList<StrokeData>, Task<(string? Text, string EngineName)>>? cloudOcr = null)
    {
        var result = BeautifyVectorStrokes(inputStrokes, mode, intensity);
        if (mode == BeautifyMode.HandwritingToText)
        {
            var linesRes = await _recognizer.RecognizeLinesAsync(inputStrokes);
            string finalText = linesRes.FullText;
            var finalLines = linesRes.Lines;
            string engineInfo = linesRes.EngineInfo;

            if (cloudOcr != null && inputStrokes.Count > 0)
            {
                try
                {
                    var (cloudText, cloudEngine) = await cloudOcr(inputStrokes);
                    string normalized = VietnameseHandwritingRecognizer.NormalizeVietnameseText(cloudText ?? string.Empty);
                    if (!string.IsNullOrWhiteSpace(normalized))
                    {
                        finalText = normalized;
                        finalLines = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                            .Select(l => l.Trim())
                            .Where(l => l.Length > 0)
                            .ToList();
                        engineInfo = $"Cloud AI Vision ({cloudEngine})";
                    }
                }
                catch
                {
                    // Fall back seamlessly to local Windows Ink Vietnamese recognizer
                }
            }

            return new BeautifyResult
            {
                Mode = result.Mode,
                Intensity = result.Intensity,
                OriginalStrokes = result.OriginalStrokes,
                BeautifiedStrokes = result.BeautifiedStrokes,
                RecognizedText = finalText,
                RecognizedLines = finalLines,
                AnchorLeftX = linesRes.LeftAnchorX,
                AnchorTopY = linesRes.TopAnchorY,
                SuggestedFontSize = Math.Clamp(linesRes.MedianLineHeight * 0.72, 20, 40),
                EngineInfo = engineInfo,
                MetricsBefore = result.MetricsBefore,
                MetricsAfter = result.MetricsAfter
            };
        }
        return result;
    }

    /// <summary>
    /// Converts recognized text lines into neat, straight-line, uniformly aligned typed TextElements
    /// using the user's chosen font family, size, style, and line spacing.
    /// </summary>
    public static List<TextElement> BuildAlignedTypedRowElements(
        string text,
        double anchorLeftX,
        double anchorTopY,
        string colorHex,
        string fontFamily,
        double fontSize,
        double lineSpacingMultiplier = 1.45,
        bool isBold = false,
        bool isItalic = false,
        string alignment = "Left")
    {
        var rows = new List<TextElement>();
        if (string.IsNullOrWhiteSpace(text)) return rows;

        var rawLines = text.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        double maxLineChars = rawLines.Max(l => l.Trim().Length);
        double uniformRowWidth = Math.Clamp(maxLineChars * fontSize * 0.62 + 48, 240, 1100);
        double rowStepY = Math.Max(fontSize * lineSpacingMultiplier, fontSize + 12);

        double alignedLeft = Math.Round(anchorLeftX / 8.0) * 8.0;
        double startY = Math.Round(anchorTopY / 8.0) * 8.0;

        for (int i = 0; i < rawLines.Length; i++)
        {
            string lineText = rawLines[i].Trim();
            if (string.IsNullOrEmpty(lineText)) continue;

            rows.Add(new TextElement
            {
                X = alignedLeft,
                Y = startY + i * rowStepY,
                Width = uniformRowWidth,
                Height = Math.Max(fontSize * 1.45, 36),
                Text = lineText,
                FontFamily = fontFamily,
                FontSize = fontSize,
                ColorHex = colorHex,
                IsBold = isBold,
                IsItalic = isItalic,
                Alignment = alignment
            });
        }
        return rows;
    }

    public BeautifyResult BeautifyVectorStrokes(
        IReadOnlyList<StrokeData> inputStrokes,
        BeautifyMode mode,
        double intensity = 0.75)
    {
        intensity = Math.Clamp(intensity, 0.0, 1.0);
        var originals = inputStrokes.Select(s => s.Clone()).ToList();
        var working = inputStrokes.Select(s =>
        {
            var copy = s.Clone();
            // Always preserve raw original points, pen type, and thickness so user can revert cleanly at any time!
            copy.OriginalPoints ??= new List<InkPoint>(s.Points);
            copy.OriginalPenType ??= s.PenType;
            copy.OriginalThickness ??= s.Thickness;
            // If already beautified previously, start cleanly from Original values so intensity slider is non-destructive!
            copy.Points = new List<InkPoint>(copy.OriginalPoints);
            copy.PenType = copy.OriginalPenType.Value;
            copy.Thickness = copy.OriginalThickness.Value;
            return copy;
        }).ToList();

        var linesBefore = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(working);
        var metricsBefore = ComputeMetrics(linesBefore);

        if (working.Count == 0 || mode == BeautifyMode.HandwritingToText)
        {
            return new BeautifyResult
            {
                Mode = mode,
                Intensity = intensity,
                OriginalStrokes = originals,
                BeautifiedStrokes = working,
                MetricsBefore = metricsBefore,
                MetricsAfter = metricsBefore
            };
        }

        // Configure mode parameters
        (double smoothStr, double stemStr, double ovalStr, double baseStr, double slantStr, double heightStr, double spaceStr,
         double spreadScale, double diacriticBoost, double diacriticCenter, double? forcedSlantRad, double thicknessBoost,
         bool useCalligraphyHarmony, bool upgradeToFountainPen) = mode switch
        {
            // Mode 1: Nhẹ - giữ nguyên phong cách cá nhân, giảm rung tay
            BeautifyMode.Light =>
                (0.50 * intensity, 0.18 * intensity, 0.12 * intensity, 0.35 * intensity, 0.20 * intensity, 0.15 * intensity, 0.20 * intensity,
                 1.0, 0.0, 0.10 * intensity, (double?)null, 1.0, false, false),

            // Mode 2: Tiêu chuẩn - cân chỉnh thẳng hàng, chiều cao & khoảng cách gọn gàng
            BeautifyMode.Standard =>
                (0.75 * intensity, 0.50 * intensity, 0.30 * intensity, 0.88 * intensity, 0.78 * intensity, 0.68 * intensity, 0.72 * intensity,
                 1.02, 0.40 * intensity, 0.45 * intensity, (double?)null, 1.0, false, false),

            // Mode 3: Chữ viết tay RẤT ĐẸP (nét thanh đậm nghệ thuật, nghiêng nhẹ tự nhiên -0.07 rad ~4°, tách dấu thoáng)
            BeautifyMode.TeacherBoard =>
                (0.88 * intensity, 0.76 * intensity, 0.48 * intensity, 0.96 * intensity, 0.92 * intensity, 0.82 * intensity, 0.86 * intensity,
                 1.0 + 0.07 * intensity, 0.95 * intensity, 0.70 * intensity, (double?)-0.07, 1.0 + 0.14 * intensity, true, true),

            // Mode 4: Chữ chuẩn NHƯ ĐÁNH MÁY (vector siêu ngay ngắn: 0° thẳng đứng, 0° đường cơ sở, nét thẳng tắp, đều cao & khoảng cách)
            BeautifyMode.NeatAligned =>
                (0.95 * intensity, 0.92 * intensity, 0.65 * intensity, 1.00 * intensity, 1.00 * intensity, 0.95 * intensity, 0.96 * intensity,
                 1.04, 0.80 * intensity, 0.88 * intensity, (double?)0.0, 1.04, false, false),

            _ => (0.5, 0.3, 0.2, 0.5, 0.5, 0.5, 0.5, 1.0, 0.0, 0.3, (double?)null, 1.0, false, false)
        };

        // Step 1: Cusp-preserving vector smoothing, stem straightening, oval harmonization & pressure shaping
        foreach (var s in working)
        {
            s.Points = StrokeVectorProcessor.SmoothVectorStroke(
                s.Points,
                smoothStr,
                mode >= BeautifyMode.TeacherBoard ? 3 : 2,
                stemStr,
                ovalStr);

            if (useCalligraphyHarmony)
            {
                StrokeVectorProcessor.ApplyPressureHarmony(s, calligraphicTaper: true, intensity);
                if (upgradeToFountainPen && s.PenType is PenType.Regular or PenType.Pencil or PenType.Marker)
                {
                    s.PenType = PenType.Fountain;
                    s.UsePressure = true;
                }
            }
            else if (mode == BeautifyMode.NeatAligned)
            {
                StrokeVectorProcessor.ApplyPressureHarmony(s, calligraphicTaper: false, intensity);
            }

            s.IsBeautified = true;
            s.BeautifyModeApplied = mode;
            if (thicknessBoost > 1.01)
                s.Thickness = Math.Round(s.Thickness * thicknessBoost, 2);
        }

        // Step 2: Re-group smoothed strokes into lines, words, and Vietnamese glyph+diacritic clusters
        var lines = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(working);
        foreach (var line in lines)
        {
            double targetBaselineY = line.BaselineIntercept + line.BaselineSlope *
                (line.Words.Count > 0 ? line.Words[0].Bounds.X : 0);
            var allBaseGlyphs = line.Words.SelectMany(w => w.Glyphs).ToList();
            if (allBaseGlyphs.Count > 0)
                targetBaselineY = allBaseGlyphs.Average(g => line.BaselineYAt(g.BaseBounds.CenterX));

            double targetSlant = forcedSlantRad ?? line.MedianSlantRad;

            foreach (var word in line.Words)
            {
                foreach (var glyph in word.Glyphs)
                {
                    StrokeVectorProcessor.TransformGlyphCluster(
                        glyph,
                        line,
                        targetBaselineY,
                        targetSlant,
                        baseStr,
                        slantStr,
                        heightStr,
                        spreadScale,
                        diacriticBoost,
                        diacriticCenter);
                }
            }

            // Step 3: Inter-character and inter-word spacing regularization (moves diacritics rigidly with host glyph!)
            if (spaceStr > 0.05)
                RegularizeLineSpacing(line, spaceStr);
        }

        var linesAfter = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(working);
        var metricsAfter = ComputeMetrics(linesAfter);

        return new BeautifyResult
        {
            Mode = mode,
            Intensity = intensity,
            OriginalStrokes = originals,
            BeautifiedStrokes = working,
            MetricsBefore = metricsBefore,
            MetricsAfter = metricsAfter
        };
    }

    public static List<StrokeData> RevertToOriginal(IReadOnlyList<StrokeData> strokes)
    {
        return strokes.Select(s =>
        {
            var copy = s.Clone();
            if (copy.OriginalPoints != null && copy.OriginalPoints.Count > 0)
            {
                copy.Points = new List<InkPoint>(copy.OriginalPoints);
            }
            if (copy.OriginalPenType.HasValue)
                copy.PenType = copy.OriginalPenType.Value;
            if (copy.OriginalThickness.HasValue)
                copy.Thickness = copy.OriginalThickness.Value;
            copy.IsBeautified = false;
            copy.BeautifyModeApplied = null;
            return copy;
        }).ToList();
    }

    private static void RegularizeLineSpacing(HandwritingLine line, double strength)
    {
        if (line.Words.Count == 0) return;

        double targetCharGap = Math.Clamp(line.MedianCharGap, 4.0, Math.Max(10.0, line.MedianXHeight * 0.45));
        double targetWordGap = Math.Max(targetCharGap * 3.0, line.MedianXHeight * 0.85);

        double cursorX = line.Words[0].Glyphs[0].BaseBounds.X;

        for (int wi = 0; wi < line.Words.Count; wi++)
        {
            var word = line.Words[wi];
            for (int gi = 0; gi < word.Glyphs.Count; gi++)
            {
                var glyph = word.Glyphs[gi];
                double currentX = glyph.BaseBounds.X;
                double shiftX = (cursorX - currentX) * strength;

                if (Math.Abs(shiftX) > 0.1)
                {
                    foreach (var s in glyph.AllStrokes)
                        s.Translate(shiftX, 0);
                    glyph.RecomputeBounds();
                }

                cursorX = glyph.BaseBounds.Right + targetCharGap;
            }

            if (wi < line.Words.Count - 1)
            {
                double nextRawStart = line.Words[wi + 1].Glyphs[0].BaseBounds.X;
                double desiredNextStart = cursorX - targetCharGap + targetWordGap;
                cursorX = nextRawStart + (desiredNextStart - nextRawStart) * strength;
            }
        }
    }

    private static HandwritingQualityMetrics ComputeMetrics(List<HandwritingLine> lines)
    {
        if (lines.Count == 0) return new HandwritingQualityMetrics(0, 0, 1.0, 0, 0, 0);

        double avgTiltDeg = lines.Average(l => Math.Abs(Math.Atan(l.BaselineSlope) * 180.0 / Math.PI));
        var allGlyphs = lines.SelectMany(l => l.Words).SelectMany(w => w.Glyphs).ToList();
        int diacriticsCount = allGlyphs.Sum(g => g.DiacriticStrokes.Count);

        double heightVar = 0;
        if (allGlyphs.Count > 1)
        {
            var heights = allGlyphs.Select(g => g.BaseBounds.Height).ToList();
            double mean = heights.Average();
            if (mean > 1)
                heightVar = Math.Sqrt(heights.Average(h => (h - mean) * (h - mean))) / mean;
        }

        double spacingReg = 1.0;
        var gaps = new List<double>();
        foreach (var w in lines.SelectMany(l => l.Words))
        {
            for (int i = 1; i < w.Glyphs.Count; i++)
                gaps.Add(Math.Max(0, w.Glyphs[i].BaseBounds.X - w.Glyphs[i - 1].BaseBounds.Right));
        }
        if (gaps.Count > 1)
        {
            double meanGap = gaps.Average();
            double stdGap = Math.Sqrt(gaps.Average(g => (g - meanGap) * (g - meanGap)));
            spacingReg = Math.Clamp(1.0 - stdGap / Math.Max(10.0, meanGap * 2.5), 0.1, 1.0);
        }

        int wordCount = lines.Sum(l => l.Words.Count);
        return new HandwritingQualityMetrics(
            Math.Round(avgTiltDeg, 1),
            Math.Round(heightVar, 2),
            Math.Round(spacingReg, 2),
            lines.Count,
            wordCount,
            diacriticsCount);
    }
}
