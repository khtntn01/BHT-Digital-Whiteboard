using BHT.AI.Recognition;
using BHT.Core.Models;
using BHT.DrawingTools;

namespace BHT.Tests;

public sealed class ObjectInspectorTests
{
    [Fact]
    public void Inspect_EachShapeKind_ExposesDistinctTypeSpecificProperties()
    {
        var circle = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.Circle, Width = 120, Height = 120 } },
            Array.Empty<StrokeData>());
        Assert.True(circle.ShowShape);
        Assert.False(circle.ShowWidthHeightBoxes);
        Assert.True(circle.ShowShapeCircleMetrics);
        Assert.True(circle.ShowShapeCircleCenter);
        Assert.True(circle.ShowShapeCircleRadiusLine);
        Assert.False(circle.ShowShapeRotation);
        Assert.True(circle.ShowShapeFill);
        Assert.Contains("HÌNH TRÒN", circle.HeaderTitle);

        var square = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.Square, Width = 100, Height = 100 } },
            Array.Empty<StrokeData>());
        Assert.True(square.ShowShapeSquareSide);
        Assert.False(square.ShowWidthHeightBoxes);
        Assert.False(square.ShowShapeCircleMetrics);
        Assert.True(square.ShowShapeRotation);
        Assert.True(square.ShowShapeFill);
        Assert.Contains("HÌNH VUÔNG", square.HeaderTitle);

        var ellipse = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.Ellipse, Width = 180, Height = 90 } },
            Array.Empty<StrokeData>());
        Assert.True(ellipse.ShowShapeEllipseAxes);
        Assert.False(ellipse.ShowShapeCircleMetrics);
        Assert.True(ellipse.ShowShapeCircleCenter);
        Assert.False(ellipse.ShowWidthHeightBoxes);
        Assert.True(ellipse.ShowShapeRotation);
        Assert.Contains("HÌNH ELIP", ellipse.HeaderTitle);

        var arrow = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.Arrow, ControlPoints = { new(0, 0), new(120, 40) } } },
            Array.Empty<StrokeData>());
        Assert.False(arrow.ShowPositionAndSize);
        Assert.True(arrow.ShowShapeLineMetrics);
        Assert.True(arrow.ShowShapeArrowExtra);
        Assert.False(arrow.ShowShapeFill);
        Assert.False(arrow.ShowShapeRotation);

        var arc = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.CircularArc, Width = 140, Height = 140 } },
            Array.Empty<StrokeData>());
        Assert.True(arc.ShowShapeCircleMetrics);
        Assert.True(arc.ShowShapeArcAngles);
        Assert.False(arc.ShowWidthHeightBoxes);
        Assert.False(arc.ShowShapeFill);
        Assert.True(arc.ShowShapeRotation);

        var tri = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.Triangle, Width = 160, Height = 120 } },
            Array.Empty<StrokeData>());
        Assert.True(tri.ShowWidthHeightBoxes);
        Assert.Equal("Độ rộng đáy (px):", tri.WidthLabel);
        Assert.Equal("Chiều cao Δ (px):", tri.HeightLabel);
        Assert.True(tri.ShowShapeFill);
        Assert.True(tri.ShowShapeRotation);

        var axis = ObjectInspectorService.Inspect(
            new BoardElement[] { new ShapeElement { ShapeKind = ShapeKind.CoordinateAxis, Width = 400, Height = 300 } },
            Array.Empty<StrokeData>());
        Assert.True(axis.ShowShapeAxisOptions);
        Assert.False(axis.ShowShapeFill);
        Assert.False(axis.ShowShapeRotation);
    }

    [Fact]
    public void Inspect_EachNonShapeElementAndStrokes_ExposesItsOwnParameters()
    {
        var s3d = ObjectInspectorService.Inspect(
            new BoardElement[] { new Solid3DElement { SolidKind = Solid3DKind.Cone } },
            Array.Empty<StrokeData>());
        Assert.True(s3d.ShowSolid3D);
        Assert.False(s3d.ShowShape);
        Assert.False(s3d.ShowElementRotation);
        Assert.Contains("3D", s3d.HeaderTitle);

        var text = ObjectInspectorService.Inspect(
            new BoardElement[] { new TextElement { Text = "Xin chào" } },
            Array.Empty<StrokeData>());
        Assert.True(text.ShowText);
        Assert.True(text.ShowElementRotation);
        Assert.False(text.ShowShape);

        var math = ObjectInspectorService.Inspect(
            new BoardElement[] { new MathElement { Latex = "a^2+b^2=c^2" } },
            Array.Empty<StrokeData>());
        Assert.True(math.ShowMath);
        Assert.True(math.ShowElementRotation);
        Assert.False(math.ShowImage);

        var img = ObjectInspectorService.Inspect(
            new BoardElement[] { new ImageElement { SourcePath = "photo.png", Opacity = 0.8 } },
            Array.Empty<StrokeData>());
        Assert.True(img.ShowImage);
        Assert.True(img.ShowElementRotation);
        Assert.False(img.ShowPdf);

        var pdf = ObjectInspectorService.Inspect(
            new BoardElement[] { new PdfPageElement { SourcePdfPath = "doc.pdf", PageNumber = 3 } },
            Array.Empty<StrokeData>());
        Assert.True(pdf.ShowPdf);
        Assert.True(pdf.ShowElementRotation);
        Assert.Contains("#3", pdf.SummaryText);

        var video = ObjectInspectorService.Inspect(
            new BoardElement[] { new VideoElement { Title = "Thí nghiệm Ôm", SourcePath = "clip.mp4" } },
            Array.Empty<StrokeData>());
        Assert.True(video.ShowVideo);
        Assert.True(video.ShowElementRotation);
        Assert.Contains("VIDEO", video.HeaderTitle);

        var mask = ObjectInspectorService.Inspect(
            new BoardElement[] { new MaskCurtainElement { Label = "Đáp án", IsRevealed = false } },
            Array.Empty<StrokeData>());
        Assert.True(mask.ShowMask);
        Assert.True(mask.ShowElementRotation);

        var stroke = new StrokeData
        {
            Points = { new InkPoint(10, 10), new InkPoint(50, 50) },
            Thickness = 3.5,
            PenType = PenType.Fountain
        };
        var strokeState = ObjectInspectorService.Inspect(Array.Empty<BoardElement>(), new[] { stroke });
        Assert.True(strokeState.ShowStrokes);
        Assert.True(strokeState.ShowPositionAndSize);
        Assert.True(strokeState.ShowRevealOrder);
        Assert.False(strokeState.ShowOrderLock);
    }

    [Fact]
    public void Inspect_GroupedMixedSelection_AllowsInspectingAllOrIndividualComponent()
    {
        var axis = new ShapeElement { ShapeKind = ShapeKind.CoordinateAxis, Width = 400, Height = 300 };
        var curve = new ShapeElement { ShapeKind = ShapeKind.Curve, ControlPoints = { new(0, 0), new(10, 10), new(20, 40), new(30, 90) } };
        var label = new TextElement { Text = "y = x^2" };
        var stroke = new StrokeData { Points = { new InkPoint(5, 5), new InkPoint(25, 25) } };

        var allState = ObjectInspectorService.Inspect(
            new BoardElement[] { axis, curve, label },
            new[] { stroke });

        Assert.True(allState.ShowComponentSelector);
        Assert.Equal(ObjectInspectorService.AllTargetKey, allState.ActiveTargetKey);
        Assert.Equal(5, allState.Components.Count); // ALL + 3 elements + 1 stroke group
        Assert.True(allState.ShowShape);
        Assert.True(allState.HasMixedShapeKinds);
        Assert.True(allState.ShowText);
        Assert.True(allState.ShowStrokes);

        var textFocus = ObjectInspectorService.Inspect(
            new BoardElement[] { axis, curve, label },
            new[] { stroke },
            ObjectInspectorService.MakeElementKey(label.Id));
        Assert.False(textFocus.ShowShape);
        Assert.False(textFocus.ShowStrokes);
        Assert.True(textFocus.ShowText);
        Assert.Same(label, textFocus.PrimaryText);

        var axisFocus = ObjectInspectorService.Inspect(
            new BoardElement[] { axis, curve, label },
            new[] { stroke },
            ObjectInspectorService.MakeElementKey(axis.Id));
        Assert.True(axisFocus.ShowShape);
        Assert.False(axisFocus.HasMixedShapeKinds);
        Assert.True(axisFocus.ShowShapeAxisOptions);
        Assert.False(axisFocus.ShowText);
    }

    [Fact]
    public void InspectorMutations_ApplyGeometryAndRespectLock()
    {
        var sq = new ShapeElement { ShapeKind = ShapeKind.Square, X = 100, Y = 100, Width = 80, Height = 80 };
        ObjectInspectorService.ApplySquareSide(sq, 120);
        Assert.Equal(120, sq.Width, 3);
        Assert.Equal(120, sq.Height, 3);
        Assert.Equal(80, sq.X, 3);
        Assert.Equal(80, sq.Y, 3);

        var ell = new ShapeElement { ShapeKind = ShapeKind.Ellipse, X = 100, Y = 100, Width = 100, Height = 60 };
        ObjectInspectorService.ApplyEllipseRadii(ell, 75, 45);
        Assert.Equal(150, ell.Width, 3);
        Assert.Equal(90, ell.Height, 3);

        var dashed = new ShapeElement { ShapeKind = ShapeKind.DashedLine, IsDashed = true, LineDashPattern = "Dash" };
        ObjectInspectorService.ApplyShapeDashPattern(dashed, "Dot");
        Assert.Equal("Dot", ObjectInspectorService.GetEffectiveDashPattern(dashed));
        ObjectInspectorService.ApplyShapeDashPattern(dashed, "Solid");
        Assert.Equal(ShapeKind.Line, dashed.ShapeKind);
        Assert.False(dashed.IsDashed);
        Assert.Equal("Solid", ObjectInspectorService.GetEffectiveDashPattern(dashed));

        var line = new ShapeElement { ShapeKind = ShapeKind.Line };
        ObjectInspectorService.ApplyLineEndpoints(line, 10, 20, 110, 20);
        Assert.Equal(100, ObjectInspectorService.GetLineLength(line), 3);
        Assert.Equal(0, ObjectInspectorService.GetLineAngleDegrees(line), 3);

        var page = new BoardPage();
        var lockedImg = new ImageElement { X = 50, Y = 60, Width = 200, Height = 150, IsLocked = true };
        page.Elements.Add(lockedImg);
        var sel = new SelectionManager();
        sel.SelectedElementIds.Add(lockedImg.Id);
        sel.TranslateSelection(page, 40, 40);
        sel.ScaleSelection(page, 50, 60, 2.0, 2.0);
        Assert.Equal(50, lockedImg.X, 3);
        Assert.Equal(60, lockedImg.Y, 3);
        Assert.Equal(200, lockedImg.Width, 3);
        Assert.Equal(150, lockedImg.Height, 3);
    }

    [Fact]
    public void Inspect_FunctionGraphGroup_ExposesFullGraphParametersAndMetadata()
    {
        var graphItems = FunctionGraphBuilder.BuildMultiGraphElements(
            new[] { ("y = x^2", "#FF1D4ED8"), ("y = 2x + 1", "#FFDC2626") },
            worldX: 50,
            worldY: 60,
            width: 500,
            height: 400,
            xRange: 5.0,
            curveThickness: 3.5,
            showNumbers: true,
            showGridLines: true,
            showAxisNames: true,
            pxPerUnit: 40.0,
            isDashed: true,
            xMinCustom: -4.0,
            xMaxCustom: 5.0);

        var axis = Assert.Single(graphItems.OfType<ShapeElement>(), s => s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.Equal(2, axis.GraphFunctions.Count);
        Assert.Equal(-4.0, axis.GraphXMin, 3);
        Assert.Equal(5.0, axis.GraphXMax, 3);
        Assert.Equal(3.5, axis.GraphCurveThickness, 3);
        Assert.True(axis.GraphCurveDashed);

        var clonedAxis = Assert.IsType<ShapeElement>(axis.Clone());
        Assert.Equal(2, clonedAxis.GraphFunctions.Count);
        Assert.Equal("y = 2x + 1", clonedAxis.GraphFunctions[1].Expression);

        var state = ObjectInspectorService.Inspect(graphItems, Array.Empty<StrokeData>());
        Assert.True(state.ShowFunctionGraph);
        Assert.Same(axis, state.PrimaryGraphAxis);
        Assert.False(state.HasMixedShapeKinds);
        Assert.True(state.ShowShapeAxisOptions);
        Assert.False(state.ShowText);
        Assert.Contains("ĐỒ THỊ HÀM SỐ", state.HeaderTitle);

        var (funcs, xMin, xMax, cThick, cDashed) = ObjectInspectorService.ExtractGraphSpec(graphItems, axis);
        Assert.Equal(2, funcs.Count);
        Assert.Equal("y = x^2", funcs[0].Expression);
        Assert.Equal("#FFDC2626", funcs[1].ColorHex);
        Assert.Equal(-4.0, xMin, 3);
        Assert.Equal(5.0, xMax, 3);
        Assert.Equal(3.5, cThick, 3);
        Assert.True(cDashed);
    }
}
