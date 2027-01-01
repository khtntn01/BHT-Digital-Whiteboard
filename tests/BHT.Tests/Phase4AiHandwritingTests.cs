using BHT.AI.Handwriting;
using BHT.Core.Models;

namespace BHT.Tests;

public class Phase4AiHandwritingTests
{
    private static List<StrokeData> CreateTiltedVietnameseSampleStrokes()
    {
        // Simulates handwritten "Tiếng Việt" tilted downwards at ~10 degrees with jitter & Vietnamese diacritics
        var strokes = new List<StrokeData>();

        // Helper for tilted baseline Y
        static double BaseY(double x) => 200 + (x - 100) * 0.18;

        // Uppercase 'T' at x=100..130 (vertical stem + top bar)
        strokes.Add(MakeJitterStroke(115, BaseY(115) - 52, 115, BaseY(115), "#FF1D4ED8", 3.5));
        strokes.Add(MakeJitterStroke(100, BaseY(100) - 52, 130, BaseY(130) - 52, "#FF1D4ED8", 3.5));

        // 'i' + dot above at x=142
        strokes.Add(MakeJitterStroke(142, BaseY(142) - 30, 142, BaseY(142), "#FF1D4ED8", 3.5));
        strokes.Add(MakeDotStroke(142, BaseY(142) - 42, "#FF1D4ED8", 3.5));

        // 'ê' at x=160..185 + circumflex '^' (two angled strokes or single ^) + acute accent '´' (sắc)
        strokes.Add(MakeLoopStroke(172, BaseY(172) - 16, 12, 16, "#FF1D4ED8", 3.5));
        strokes.Add(MakeCaretStroke(172, BaseY(172) - 38, "#FF1D4ED8", 3.5)); // dấu mũ ^
        strokes.Add(MakeJitterStroke(182, BaseY(182) - 48, 190, BaseY(190) - 56, "#FF1D4ED8", 3.5)); // dấu sắc ´

        // 'n' at x=200..226
        strokes.Add(MakeJitterStroke(200, BaseY(200) - 30, 200, BaseY(200), "#FF1D4ED8", 3.5));
        strokes.Add(MakeJitterStroke(200, BaseY(200) - 24, 224, BaseY(224), "#FF1D4ED8", 3.5));

        // Space -> Word 2: "Việt" starting at x=275
        // 'V' at x=275..305
        strokes.Add(MakeVStroke(275, BaseY(275) - 48, 290, BaseY(290), 305, BaseY(305) - 48, "#FF1D4ED8", 3.5));

        // 'i' + dot at x=318
        strokes.Add(MakeJitterStroke(318, BaseY(318) - 30, 318, BaseY(318), "#FF1D4ED8", 3.5));
        strokes.Add(MakeDotStroke(318, BaseY(318) - 42, "#FF1D4ED8", 3.5));

        // 'ệ' at x=338..362 + circumflex '^' + dot below '.' (dấu nặng)
        strokes.Add(MakeLoopStroke(350, BaseY(350) - 16, 12, 16, "#FF1D4ED8", 3.5));
        strokes.Add(MakeCaretStroke(350, BaseY(350) - 38, "#FF1D4ED8", 3.5)); // mũ ^
        strokes.Add(MakeDotStroke(350, BaseY(350) + 10, "#FF1D4ED8", 3.5)); // dấu nặng .

        // 't' at x=376..396
        strokes.Add(MakeJitterStroke(386, BaseY(386) - 44, 386, BaseY(386), "#FF1D4ED8", 3.5));
        strokes.Add(MakeJitterStroke(376, BaseY(376) - 28, 396, BaseY(396) - 28, "#FF1D4ED8", 3.5));

        return strokes;
    }

    private static StrokeData MakeJitterStroke(double x1, double y1, double x2, double y2, string color, double thickness)
    {
        var s = new StrokeData { ColorHex = color, Thickness = thickness, PenType = PenType.Fountain };
        int n = 10;
        for (int i = 0; i <= n; i++)
        {
            double t = (double)i / n;
            double jitter = (i % 2 == 0 ? 1.8 : -1.8);
            s.Points.Add(new InkPoint(x1 + (x2 - x1) * t + jitter * 0.5, y1 + (y2 - y1) * t + jitter, 0.5f));
        }
        return s;
    }

    private static StrokeData MakeDotStroke(double cx, double cy, string color, double thickness)
    {
        var s = new StrokeData { ColorHex = color, Thickness = thickness, PenType = PenType.Fountain };
        s.Points.Add(new InkPoint(cx - 2, cy, 0.6f));
        s.Points.Add(new InkPoint(cx + 2, cy + 2, 0.6f));
        return s;
    }

    private static StrokeData MakeCaretStroke(double cx, double cy, string color, double thickness)
    {
        var s = new StrokeData { ColorHex = color, Thickness = thickness, PenType = PenType.Fountain };
        s.Points.Add(new InkPoint(cx - 8, cy + 6, 0.5f));
        s.Points.Add(new InkPoint(cx, cy - 4, 0.7f));
        s.Points.Add(new InkPoint(cx + 8, cy + 6, 0.5f));
        return s;
    }

    private static StrokeData MakeLoopStroke(double cx, double cy, double rx, double ry, string color, double thickness)
    {
        var s = new StrokeData { ColorHex = color, Thickness = thickness, PenType = PenType.Fountain };
        for (int i = 0; i <= 16; i++)
        {
            double a = i * 2 * Math.PI / 16;
            s.Points.Add(new InkPoint(cx + rx * Math.Cos(a), cy + ry * Math.Sin(a), 0.55f));
        }
        return s;
    }

    private static StrokeData MakeVStroke(double x1, double y1, double x2, double y2, double x3, double y3, string color, double thickness)
    {
        var s = new StrokeData { ColorHex = color, Thickness = thickness, PenType = PenType.Fountain };
        s.Points.Add(new InkPoint(x1, y1, 0.5f));
        s.Points.Add(new InkPoint((x1 + x2) * 0.5, (y1 + y2) * 0.5, 0.6f));
        s.Points.Add(new InkPoint(x2, y2, 0.7f));
        s.Points.Add(new InkPoint((x2 + x3) * 0.5, (y2 + y3) * 0.5, 0.6f));
        s.Points.Add(new InkPoint(x3, y3, 0.5f));
        return s;
    }

    [Fact]
    public void StrokeGrouping_GroupsVietnameseWordsAndPreservesDiacritics()
    {
        var strokes = CreateTiltedVietnameseSampleStrokes();
        var lines = StrokeGroupingEngine.GroupIntoLinesWordsAndGlyphs(strokes);

        Assert.Single(lines);
        Assert.Equal(2, lines[0].Words.Count);
        int totalDiacritics = lines[0].Words.SelectMany(w => w.Glyphs).Sum(g => g.DiacriticStrokes.Count);
        Assert.True(totalDiacritics >= 4); // i dots, ^, sắc, nặng attached to host characters
        Assert.True(lines[0].BaselineSlope > 0.10); // detects ~10 degree downward tilt
    }

    [Theory]
    [InlineData(BeautifyMode.Light)]
    [InlineData(BeautifyMode.Standard)]
    [InlineData(BeautifyMode.TeacherBoard)]
    [InlineData(BeautifyMode.NeatAligned)]
    public void VectorBeautifier_LevelsBaseline_PreservesColorAndAllowsRevert(BeautifyMode mode)
    {
        var strokes = CreateTiltedVietnameseSampleStrokes();
        var svc = new HandwritingBeautifierService();

        var result = svc.BeautifyVectorStrokes(strokes, mode, intensity: 0.9);

        Assert.Equal(strokes.Count, result.BeautifiedStrokes.Count);
        Assert.All(result.BeautifiedStrokes, s =>
        {
            Assert.True(s.IsBeautified);
            Assert.Equal("#FF1D4ED8", s.ColorHex);
            Assert.Equal(PenType.Fountain, s.PenType);
            Assert.NotNull(s.OriginalPoints);
        });

        // Baseline tilt should be noticeably reduced in Standard/TeacherBoard/NeatAligned
        if (mode != BeautifyMode.Light)
        {
            Assert.True(result.MetricsAfter.BaselineTiltDegrees < result.MetricsBefore.BaselineTiltDegrees,
                $"Mode {mode}: Before={result.MetricsBefore.BaselineTiltDegrees}, After={result.MetricsAfter.BaselineTiltDegrees}");
        }

        // Diacritics count must remain preserved
        Assert.True(result.MetricsAfter.DiacriticsPreservedCount >= 3);

        // Revert to original must restore exact original points, PenType and Thickness
        var reverted = HandwritingBeautifierService.RevertToOriginal(result.BeautifiedStrokes);
        Assert.All(reverted, s => Assert.False(s.IsBeautified));
        Assert.Equal(strokes[0].Points[0].X, reverted[0].Points[0].X, 4);
        Assert.Equal(strokes[0].Points[0].Y, reverted[0].Points[0].Y, 4);
        Assert.Equal(PenType.Fountain, reverted[0].PenType);
        Assert.Equal(3.5, reverted[0].Thickness, 3);
    }

    [Fact]
    public void TeacherBoardAndNeatAligned_ProduceCalligraphicHarmonyAndTypographicStraightness()
    {
        var wavyStem = new StrokeData { PenType = PenType.Regular, Thickness = 3.2 };
        for (int i = 0; i <= 12; i++)
        {
            double y = 100 + i * 5;
            double wobble = (i % 2 == 0 ? 1.5 : -1.5);
            wavyStem.Points.Add(new InkPoint(120 + wobble, y, 0.5f));
        }
        var wavyLoop = MakeLoopStroke(170, 140, 14, 20, "#FF111827", 3.2);
        wavyLoop.PenType = PenType.Regular;

        var svc = new HandwritingBeautifierService();

        // Mode 3: Chữ viết tay rất đẹp -> calligraphic pressure modulation + Fountain pen
        var res3 = svc.BeautifyVectorStrokes(new[] { wavyStem, wavyLoop }, BeautifyMode.TeacherBoard, 1.0);
        Assert.Equal(PenType.Fountain, res3.BeautifiedStrokes[0].PenType);
        Assert.True(res3.BeautifiedStrokes[0].Points.Max(p => p.Pressure) > res3.BeautifiedStrokes[0].Points.Min(p => p.Pressure));

        // Mode 4: Chữ chuẩn như đánh máy -> straightens stem wobble dramatically & keeps uniform pressure
        var res4 = svc.BeautifyVectorStrokes(new[] { wavyStem, wavyLoop }, BeautifyMode.NeatAligned, 1.0);
        double minXAfter = res4.BeautifiedStrokes[0].Points.Min(p => p.X);
        double maxXAfter = res4.BeautifiedStrokes[0].Points.Max(p => p.X);
        Assert.True((maxXAfter - minXAfter) < 3.0, $"Expected straightened vertical stem width < 3.0, got {maxXAfter - minXAfter}");
    }

    [Fact]
    public async Task HandwritingRecognizer_RecognizeAsync_ReturnsNonEmptyResultWithoutCrashing()
    {
        var strokes = CreateTiltedVietnameseSampleStrokes();
        var svc = new HandwritingBeautifierService();
        var result = await svc.BeautifyAsync(strokes, BeautifyMode.HandwritingToText, 1.0);
        Assert.NotNull(result.RecognizedText);
        Assert.False(string.IsNullOrWhiteSpace(result.RecognizedText));
    }

    [Fact]
    public void VietnameseRecognizerMatching_And_InkNormalization_WorkCorrectly()
    {
        // Must match Microsoft's official Vietnamese Windows Ink recognizer name!
        Assert.True(VietnameseHandwritingRecognizer.IsVietnameseRecognizerName("Microsoft bộ nhận dạng chữ viết tay Việt Nam"));
        Assert.True(VietnameseHandwritingRecognizer.IsVietnameseRecognizerName("Microsoft Vietnamese Handwriting Recognizer"));
        Assert.True(VietnameseHandwritingRecognizer.IsVietnameseRecognizerName("Tiếng Việt"));
        Assert.False(VietnameseHandwritingRecognizer.IsVietnameseRecognizerName("Microsoft English (US) Handwriting Recognizer"));

        // Normalization must move negative/tiny zoomed strokes to positive DIP space (~72px body height)
        var tinyNegative = new List<StrokeData>
        {
            new()
            {
                Points =
                {
                    new InkPoint(-300, -150, 0.5f),
                    new InkPoint(-300, -150, 0.5f), // duplicate
                    new InkPoint(-300, -135, 0.5f)  // 15px tall vertical stem
                }
            },
            new()
            {
                Points =
                {
                    new InkPoint(-290, -150, 0.5f),
                    new InkPoint(-260, -150, 0.5f)  // sparse 30px mouse jump
                }
            }
        };

        var inkContainer = VietnameseHandwritingRecognizer.BuildNormalizedInkStrokeContainer(tinyNegative);
        var builtStrokes = inkContainer.GetStrokes();
        Assert.Equal(2, builtStrokes.Count);
        Assert.True(builtStrokes[0].BoundingRect.X >= 40);
        Assert.True(builtStrokes[0].BoundingRect.Y >= 40);
        Assert.True(builtStrokes[0].BoundingRect.Height >= 55); // Scaled up cleanly from 15px -> ~72px!
        Assert.True(builtStrokes[1].GetInkPoints().Count >= 4); // Sparse jump densified for curve tracking
    }

    [Fact]
    public async Task WindowsInkVietnameseRecognizer_SelectsVietnameseEngine_WhenInstalled()
    {
        var strokes = CreateTiltedVietnameseSampleStrokes();
        var rec = new VietnameseHandwritingRecognizer();
        var linesRes = await rec.RecognizeLinesAsync(strokes);

        Assert.False(string.IsNullOrWhiteSpace(linesRes.FullText));
        // On Windows machines with Vietnamese Ink pack installed, must select Vietnamese recognizer (not English or fallback!)
        var check = new Windows.UI.Input.Inking.InkRecognizerContainer();
        if (check.GetRecognizers().Any(r => VietnameseHandwritingRecognizer.IsVietnameseRecognizerName(r.Name)))
        {
            Assert.False(linesRes.UsedFallback);
            Assert.True(VietnameseHandwritingRecognizer.IsVietnameseRecognizerName(linesRes.EngineInfo),
                $"Expected Vietnamese Windows Ink recognizer, got: {linesRes.EngineInfo}");
        }
    }
}
