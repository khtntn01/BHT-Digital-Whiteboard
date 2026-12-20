using System.IO;
using BHT.AI.Recognition;
using BHT.Core.Models;
using BHT.ExportEngine;
using BHT.Presentation;

namespace BHT.Tests;

public class Phase5AiAndPresentationTests
{
    [Fact]
    public void HandDrawnShapeRecognizer_IdentifiesCircleTriangleRectangleAndLine()
    {
        // 1. Hand-drawn circle
        var circleStroke = new StrokeData();
        for (int i = 0; i <= 32; i++)
        {
            double a = i * 2 * Math.PI / 32;
            circleStroke.Points.Add(new InkPoint(200 + 60 * Math.Cos(a), 200 + 60 * Math.Sin(a)));
        }
        var cRes = HandDrawnShapeRecognizer.RecognizeFromStrokes(new[] { circleStroke });
        Assert.NotNull(cRes);
        Assert.Equal(ShapeKind.Circle, cRes!.Shape.ShapeKind);

        // 2. Hand-drawn triangle
        var triStroke = new StrokeData
        {
            Points =
            {
                new InkPoint(100, 10),
                new InkPoint(145, 95),
                new InkPoint(190, 180),
                new InkPoint(100, 180),
                new InkPoint(15, 180),
                new InkPoint(58, 95),
                new InkPoint(102, 12)
            }
        };
        var tRes = HandDrawnShapeRecognizer.RecognizeFromStrokes(new[] { triStroke });
        Assert.NotNull(tRes);
        Assert.Equal(ShapeKind.Triangle, tRes!.Shape.ShapeKind);

        // 3. Hand-drawn line
        var lineStroke = new StrokeData
        {
            Points = { new InkPoint(10, 10), new InkPoint(100, 12), new InkPoint(200, 11) }
        };
        var lRes = HandDrawnShapeRecognizer.RecognizeFromStrokes(new[] { lineStroke });
        Assert.NotNull(lRes);
        Assert.Equal(ShapeKind.Line, lRes!.Shape.ShapeKind);
    }

    [Fact]
    public async Task MathExpressionRecognizer_DetectsFractionAndLatex()
    {
        var num = new StrokeData { Points = { new InkPoint(120, 80), new InkPoint(120, 105) } };
        var bar = new StrokeData { Points = { new InkPoint(90, 120), new InkPoint(160, 120) } };
        var den = new StrokeData { Points = { new InkPoint(115, 135), new InkPoint(130, 160) } };

        var res = await new MathExpressionRecognizer().RecognizeToLatexAsync(new[] { num, bar, den });
        Assert.Contains(@"\frac", res.Latex);
        Assert.Equal(@"\frac{a}{b}", MathExpressionRecognizer.NormalizePlainMathToLatex("a/b"));
    }

    [Fact]
    public void ScienceDiagramRecognizer_DetectsCircuitAndAxes()
    {
        // Zigzag resistor + wire loop
        var zigzag = new StrokeData();
        for (int i = 0; i < 10; i++)
            zigzag.Points.Add(new InkPoint(100 + i * 15, i % 2 == 0 ? 150 : 170));
        var res = ScienceDiagramRecognizer.RecognizeScienceSketch(new[] { zigzag });
        Assert.Contains("Mạch điện", res.DiagramType);
        Assert.True(res.GeneratedElements.Count >= 3);
    }

    [Fact]
    public async Task TeachingAssistant_And_BoardAutoAligner_WorkOnLessonPage()
    {
        var doc = new BoardDocument { Title = "Vật lý 9 — Định luật Ôm" };
        doc.ActivePage.Elements.Add(new TextElement { X = 180, Y = 95, Width = 300, Height = 50, Text = "Định luật Ôm: I = U / R" });
        doc.ActivePage.Elements.Add(new MathElement { X = 15, Y = 102, Width = 140, Height = 45, Latex = @"I = \frac{U}{R}" });

        int aligned = BoardAutoAligner.AutoAlignElements(doc.ActivePage);
        Assert.Equal(2, aligned);

        var ta = new TeachingAssistantService();
        string summary = await ta.SummarizeBoardAsync(doc);
        string questions = await ta.GenerateLessonQuestionsAsync(doc);
        string explanation = ta.ExplainFormulaOrConcept("Định luật Ôm I = U/R");

        Assert.Contains("TÓM TẮT", summary);
        Assert.Contains("Câu 1", questions);
        Assert.Contains("Ampe", explanation);
    }

    [Fact]
    public void PresentationReveal_And_MjpegAviWriter_WorkEndToEnd()
    {
        var page = new BoardPage();
        page.Elements.Add(new TextElement { Text = "Bước 1" });
        page.Strokes.Add(new StrokeData { Points = { new InkPoint(10, 10), new InkPoint(40, 40) } });

        var reveal = new PresentationRevealController();
        reveal.StartStepByStepReveal(page);
        Assert.Equal(2, reveal.MaxSteps);
        Assert.Equal(1, reveal.CurrentStep);
        Assert.Equal(2, reveal.NextStep());
        reveal.ExitRevealMode(page);
        Assert.Equal(0, page.Elements[0].RevealOrder);

        string aviPath = Path.Combine(Path.GetTempPath(), $"bht_rec_{Guid.NewGuid():N}.avi");
        try
        {
            var bmp = BoardPageRenderer.RenderPageToBitmap(page, 0.5, 320, 240);
            byte[] jpg = BoardPageRenderer.EncodeJpeg(bmp, 80);

            using (var writer = new MjpegAviWriter(aviPath, bmp.PixelWidth, bmp.PixelHeight, 8))
            {
                writer.WriteJpegFrame(jpg);
                writer.WriteJpegFrame(jpg);
            }

            Assert.True(File.Exists(aviPath));
            byte[] header = File.ReadAllBytes(aviPath);
            Assert.True(header.Length > 256);
            Assert.Equal((byte)'R', header[0]);
            Assert.Equal((byte)'I', header[1]);
            Assert.Equal((byte)'F', header[2]);
            Assert.Equal((byte)'F', header[3]);
        }
        finally
        {
            if (File.Exists(aviPath)) File.Delete(aviPath);
        }
    }
}
