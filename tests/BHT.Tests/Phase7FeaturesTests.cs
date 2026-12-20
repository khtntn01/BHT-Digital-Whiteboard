using BHT.AI.Handwriting;
using BHT.AI.Recognition;
using BHT.Core.Models;

namespace BHT.Tests;

public sealed class Phase7FeaturesTests
{
    [Fact]
    public void MathExpressionEvaluator_EvaluatesPolynomialsAndTrigFunctions()
    {
        Assert.True(MathExpressionEvaluator.TryEvaluate("y = x^2 - 4x + 3", 3.0, out double y1));
        Assert.Equal(0.0, y1, 5);

        Assert.True(MathExpressionEvaluator.TryEvaluate("y = 2x + 1", -2.0, out double y2));
        Assert.Equal(-3.0, y2, 5);

        Assert.True(MathExpressionEvaluator.TryEvaluate("y = sin(0) + abs(-5)", 0.0, out double y3));
        Assert.Equal(5.0, y3, 5);
    }

    [Fact]
    public void FunctionGraphBuilder_ProducesAxisCurveAndLabel()
    {
        var elements = FunctionGraphBuilder.BuildGraphElements("y = x^2", 100, 120, 480, 400);
        Assert.Contains(elements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.Contains(elements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Curve && s.ControlPoints.Count > 20);
        Assert.Contains(elements, e => e is TextElement t && t.Text.Contains("y = x^2"));
    }

    [Fact]
    public void PhysicsDiagramBuilder_BuildsScaledCircuitAndLens()
    {
        var circuit = PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.CircuitComplete, 200, 200, scale: 1.5);
        Assert.True(circuit.Count >= 10);
        var topLeftWire = Assert.IsType<ShapeElement>(circuit[0]);
        Assert.Equal(216.0, topLeftWire.Width, 1);
        Assert.Contains(circuit, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Rectangle && Math.Abs(s.Width - 144.0) < 1.0);

        var lens = PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.ConvergingLens, 300, 300, scale: 1.0);
        Assert.Contains(lens, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Arrow);
    }

    [Fact]
    public async Task TeachingAssistant_AskAiAndDraw_DrawsShapesPlotsGraphsAndSolvesEquations()
    {
        var assistant = new TeachingAssistantService();
        var doc = new BoardDocument();

        // 1. Sized Circle
        var circleRes = await assistant.AskAiAndDrawAsync("Vẽ hình tròn bán kính 90", doc, 100, 100);
        var circle = Assert.IsType<ShapeElement>(Assert.Single(circleRes.DrawnElements));
        Assert.Equal(ShapeKind.Circle, circle.ShapeKind);
        Assert.Equal(180.0, circle.Width, 1);
        Assert.Equal(180.0, circle.Height, 1);

        // 2. Function Graph
        var graphRes = await assistant.AskAiAndDrawAsync("Vẽ đồ thị y = 2x + 1", doc, 200, 200);
        Assert.Contains(graphRes.DrawnElements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.Contains(graphRes.DrawnElements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Curve);

        // 3. Quadratic Equation Solver
        var eqRes = await assistant.AskAiAndDrawAsync("Giải x^2 - 5x + 6 = 0", doc, 100, 100);
        Assert.Contains("x₁ = 3", eqRes.AnswerText);
        Assert.Contains("x₂ = 2", eqRes.AnswerText);
    }

    [Fact]
    public async Task HandwritingBeautifier_BuildsStraightAlignedTypedRowsWithSelectedFont()
    {
        var rows = HandwritingBeautifierService.BuildAlignedTypedRowElements(
            "Phương trình bậc hai\nGiải hệ phương trình",
            anchorLeftX: 123,
            anchorTopY: 85,
            colorHex: "#FF1E40AF",
            fontFamily: "Times New Roman",
            fontSize: 28,
            lineSpacingMultiplier: 1.5,
            isBold: true);

        Assert.Equal(2, rows.Count);
        Assert.Equal(rows[0].X, rows[1].X); // thẳng lề trái
        Assert.Equal("Times New Roman", rows[0].FontFamily);
        Assert.Equal("Times New Roman", rows[1].FontFamily);
        Assert.Equal(28, rows[0].FontSize);
        Assert.True(rows[1].Y > rows[0].Y);
        Assert.True(rows[0].IsBold);

        // Ensure BeautifyAsync in HandwritingToText mode populates RecognizedLines
        var s = new StrokeData
        {
            Points =
            {
                new InkPoint(100, 100, 0.7f, 0, 0, 0),
                new InkPoint(160, 105, 0.7f, 0, 0, 16),
                new InkPoint(220, 102, 0.7f, 0, 0, 32)
            }
        };
        var service = new HandwritingBeautifierService();
        var result = await service.BeautifyAsync(new[] { s }, BeautifyMode.HandwritingToText, 0.9);
        Assert.False(string.IsNullOrWhiteSpace(result.RecognizedText));
        Assert.NotEmpty(result.RecognizedLines);
    }

    [Fact]
    public async Task TeachingAssistant_Draws3DSolidGeometryAsRotatable3DElements()
    {
        var assistant = new TeachingAssistantService();
        var doc = new BoardDocument();
        Assert.Equal(BoardBackgroundStyle.LinedPaper, doc.ActivePage.BackgroundStyle);

        // 1. Hình chóp S.ABCD với SA vuông góc đáy -> Solid3DElement xoay được
        var pyr = await assistant.AskAiAndDrawAsync("Cho hình chóp S.ABCD có SA vuông góc với mặt phẳng đáy", doc, 100, 100);
        var pyr3d = Assert.IsType<Solid3DElement>(Assert.Single(pyr.DrawnElements));
        Assert.Equal(Solid3DKind.PyramidSquarePerpSA, pyr3d.SolidKind);

        // 2. Hình nón / Hình trụ / Hình cầu -> Solid3DElement xoay được
        var cone = await assistant.AskAiAndDrawAsync("Vẽ hình nón có bán kính đáy r và đường cao h", doc, 100, 100);
        Assert.Equal(Solid3DKind.Cone, Assert.IsType<Solid3DElement>(Assert.Single(cone.DrawnElements)).SolidKind);

        var cyl = await assistant.AskAiAndDrawAsync("Cho hình trụ có bán kính r", doc, 100, 100);
        Assert.Equal(Solid3DKind.Cylinder, Assert.IsType<Solid3DElement>(Assert.Single(cyl.DrawnElements)).SolidKind);

        var sphere = await assistant.AskAiAndDrawAsync("Vẽ hình cầu tâm O bán kính R", doc, 100, 100);
        var sp3d = Assert.IsType<Solid3DElement>(Assert.Single(sphere.DrawnElements));
        Assert.Equal(Solid3DKind.Sphere, sp3d.SolidKind);

        // 3. Per-edge customization & baking into independent editable ShapeElements
        var customPyr = new Solid3DElement
        {
            SolidKind = Solid3DKind.PyramidSquareRegular,
            X = 10,
            Y = 10,
            Width = 300,
            Height = 260,
            EdgeStyles =
            {
                ["SA"] = new Solid3DEdgeStyle { ColorHex = "#FFDC2626", Thickness = 4.5, DashOverride = true }
            }
        };
        var baked = BHT.DrawingTools.Solid3DRenderer.BakeToElements(customPyr);
        Assert.Contains(baked, e => e is ShapeElement sh && sh.StrokeColorHex == "#FFDC2626" && sh.StrokeThickness == 4.5 && sh.IsDashed);

        // Render across arbitrary 3D Yaw/Pitch angles without error
        var dv = new System.Windows.Media.DrawingVisual();
        using var dc = dv.RenderOpen();
        foreach (var kind in Enum.GetValues<Solid3DKind>())
        {
            var el = new Solid3DElement { SolidKind = kind, X = 10, Y = 10, Width = 300, Height = 260, YawDegrees = -65, PitchDegrees = 35 };
            BHT.DrawingTools.Solid3DRenderer.RenderSolid(dc, el);
        }
    }

    [Fact]
    public void PhysicsDiagramBuilder_DivergingLensHasNoArrowsAndMetersAreCentered()
    {
        var lensItems = PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.DivergingLens, 100, 100, 1.0);
        var shapes = lensItems.OfType<ShapeElement>().ToList();
        Assert.DoesNotContain(shapes, s => s.ShapeKind == ShapeKind.Arrow);
        Assert.Equal(2, shapes.Count(s => s.ShapeKind == ShapeKind.Curve));

        // Ammeter & Voltmeter letters must share exact concentric bounds with the circle
        foreach (var kind in new[] { PhysicsSymbolKind.Ammeter, PhysicsSymbolKind.Voltmeter })
        {
            var items = PhysicsDiagramBuilder.BuildPhysicsSymbol(kind, 50, 50, 1.2);
            var circle = Assert.Single(items.OfType<ShapeElement>(), s => s.ShapeKind == ShapeKind.Circle);
            var label = Assert.Single(items.OfType<TextElement>());
            Assert.Equal(circle.X, label.X, 4);
            Assert.Equal(circle.Y, label.Y, 4);
            Assert.Equal(circle.Width, label.Width, 4);
            Assert.Equal(circle.Height, label.Height, 4);
            Assert.Equal("Center", label.Alignment);
        }
    }

    [Fact]
    public async Task TeachingAssistant_Draws2DGeometryAndExtendedPhysicsFromProblems()
    {
        var assistant = new TeachingAssistantService();
        var doc = new BoardDocument();

        var rightTri = await assistant.AskAiAndDrawAsync("Cho tam giác ABC vuông tại A, đường cao AH", doc, 50, 50);
        Assert.Contains(rightTri.DrawnElements, e => e is TextElement t && t.Text == "H");
        Assert.Contains(rightTri.DrawnElements, e => e is ShapeElement s && s.IsDashed);

        var tangent = await assistant.AskAiAndDrawAsync("Từ điểm M nằm ngoài đường tròn (O) vẽ hai tiếp tuyến MA, MB", doc, 50, 50);
        Assert.Contains(tangent.DrawnElements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Circle);
        Assert.Contains(tangent.DrawnElements, e => e is TextElement t && t.Text == "M");

        var parallel = await assistant.AskAiAndDrawAsync("Cho mạch điện gồm nguồn và R1 mắc song song R2", doc, 50, 50);
        Assert.Contains(parallel.DrawnElements, e => e is TextElement t && t.Text.Contains("R₁"));

        var optics = await assistant.AskAiAndDrawAsync("Chiếu tia sáng khúc xạ qua mặt phân cách", doc, 50, 50);
        Assert.Contains(optics.DrawnElements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Arrow);

        var lever = await assistant.AskAiAndDrawAsync("Bài toán đòn bẩy có lực F1 và F2", doc, 50, 50);
        Assert.Contains(lever.DrawnElements, e => e is TextElement t && t.Text == "O");
    }

    [Fact]
    public async Task TeachingAssistant_AnalyzeImageAndDraw_HandlesBitmapWithHintOrCirclePixels()
    {
        var assistant = new TeachingAssistantService();
        var doc = new BoardDocument();

        // Create a white 120x120 bitmap containing a black ring
        int w = 120, h = 120;
        byte[] pixels = new byte[w * h];
        Array.Fill<byte>(pixels, 255);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dist = Math.Sqrt((x - 60) * (x - 60) + (y - 60) * (y - 60));
                if (Math.Abs(dist - 40) <= 2.5)
                    pixels[y * w + x] = 0;
            }
        }
        var bmp = System.Windows.Media.Imaging.BitmapSource.Create(
            w, h, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, pixels, w);
        bmp.Freeze();

        var hint = ImageProblemAnalyzer.DetectGeometricShapeHint(bmp);
        Assert.Equal("Vẽ hình tròn", hint);

        var res = await assistant.AnalyzeImageAndDrawAsync(bmp, null, doc, 100, 100);
        Assert.Contains(res.DrawnElements, e => e is ShapeElement s && s.ShapeKind == ShapeKind.Circle);
    }
}
