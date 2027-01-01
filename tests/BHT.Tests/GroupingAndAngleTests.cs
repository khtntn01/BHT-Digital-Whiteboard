using System.Windows;
using BHT.Core.Models;
using BHT.DrawingTools;

namespace BHT.Tests;

public class GroupingAndAngleTests
{
    [Fact]
    public void CompositeGroup_SelectsAllMembersByDefault_UntilExplicitlyUngrouped()
    {
        var page = new BoardPage();
        var circle = new ShapeElement { ShapeKind = ShapeKind.Circle, X = 100, Y = 100, Width = 60, Height = 60 };
        var label = new TextElement { Text = "A", X = 100, Y = 100, Width = 60, Height = 60 };
        var standalone = new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = 300, Y = 300, Width = 80, Height = 40 };

        Guid? gid = BoardElement.AssignGroup(new BoardElement[] { circle, label });
        Assert.NotNull(gid);
        Assert.Equal(gid, circle.GroupId);
        Assert.Equal(gid, label.GroupId);
        Assert.Null(standalone.GroupId);

        // Clone preserves GroupId
        var cloned = circle.Clone();
        Assert.Equal(gid, cloned.GroupId);

        page.Elements.Add(circle);
        page.Elements.Add(label);
        page.Elements.Add(standalone);

        var sel = new SelectionManager();
        // Clicking only the label must select BOTH circle and label
        Assert.True(sel.HitTestAndSelect(page, 120, 120));
        Assert.Equal(2, sel.SelectedElementIds.Count);
        Assert.Contains(circle.Id, sel.SelectedElementIds);
        Assert.Contains(label.Id, sel.SelectedElementIds);
        Assert.DoesNotContain(standalone.Id, sel.SelectedElementIds);

        // Marquee touching only edge of circle must still include label
        sel.SelectInRect(page, new WorldRect(95, 95, 12, 12));
        Assert.Equal(2, sel.SelectedElementIds.Count);

        // Explicitly ungroup -> clicking label selects only label
        Assert.Equal(2, sel.UngroupSelected(page));
        Assert.Null(circle.GroupId);
        Assert.Null(label.GroupId);

        Assert.True(sel.HitTestAndSelect(page, 120, 120));
        Assert.Single(sel.SelectedElementIds);
        Assert.Contains(label.Id, sel.SelectedElementIds);

        // Re-group manually
        sel.SelectedElementIds.Add(standalone.Id);
        Assert.NotNull(sel.GroupSelected(page));
        Assert.Equal(label.GroupId, standalone.GroupId);
    }

    [Fact]
    public void ShapeRenderer_ShiftConstrain_SnapsLineTo15DegreeIncrementsAndKeepsCircleRound()
    {
        // ~28° should snap cleanly to 30° when constrained
        double rawRad = 28.0 * Math.PI / 180.0;
        var line = ShapeRenderer.CreateFromDrag(
            ShapeKind.Line,
            new Point(0, 0),
            new Point(200 * Math.Cos(rawRad), 200 * Math.Sin(rawRad)),
            "#FF111827", "#00000000", 3.0, constrain: true);

        var p1 = line.ControlPoints[0];
        var p2 = line.ControlPoints[1];
        double actualDeg = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X) * 180.0 / Math.PI;
        Assert.Equal(30.0, actualDeg, 2);

        var circle = ShapeRenderer.CreateFromDrag(
            ShapeKind.Circle,
            new Point(10, 10),
            new Point(150, 90),
            "#FF1D4ED8", "#00000000", 3.0, constrain: true);
        Assert.Equal(circle.Width, circle.Height, 4);
    }

    [Fact]
    public void FunctionGraphBuilder_FullBhtDrawSuite_BuildsGridTangentAsymptoteIntersectionsExtremaAndArea()
    {
        var grid = BHT.AI.Recognition.FunctionGraphBuilder.BuildCoordinateGridElements(0, 0, 460, 380, true, true);
        var axis = Assert.Single(grid.OfType<ShapeElement>(), s => s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.True(axis.ShowGridNumbers);
        Assert.True(axis.ShowGridLines);

        var tangent = BHT.AI.Recognition.FunctionGraphBuilder.BuildTangentLineElements("y = x^2", 1, 0, 0, 460, 380, 6);
        Assert.Contains(tangent, e => e is TextElement t && t.Text.StartsWith("y = 2x"));

        var asymV = BHT.AI.Recognition.FunctionGraphBuilder.BuildAsymptoteElements(true, 2, 0, 0, 460, 380);
        Assert.Contains(asymV, e => e is TextElement t && t.Text == "x = 2");

        var asymH = BHT.AI.Recognition.FunctionGraphBuilder.BuildAsymptoteElements(false, -1, 0, 0, 460, 380);
        Assert.Contains(asymH, e => e is TextElement t && t.Text == "y = -1");

        // y = x^2 and y = 2x intersect at (0,0) and (2,4)
        var inter = BHT.AI.Recognition.FunctionGraphBuilder.BuildIntersectionPointsElements("y = x^2", "y = 2x", 0, 0, 460, 380, 6);
        Assert.Contains(inter, e => e is TextElement t && t.Text.StartsWith("I1("));

        // y = x^2 - 2x has local min CT at (1, -1)
        var extrema = BHT.AI.Recognition.FunctionGraphBuilder.BuildExtremaPointsElements("y = x^2 - 2x", 0, 0, 460, 380, 6);
        Assert.Contains(extrema, e => e is TextElement t && t.Text.StartsWith("CT("));

        // Area under y = x^2 from 0 to 2 ~ 8/3 = 2.67
        var area = BHT.AI.Recognition.FunctionGraphBuilder.BuildShadedAreaElements("y = x^2", 0, 2, 0, 0, 460, 380);
        Assert.Contains(area, e => e is TextElement t && t.Text.Contains("S ≈ 2"));

        // Curve point auto-eval f(2)=4, Ox roots of x^2-1 at ±1, Oy intercept
        var curvePt = BHT.AI.Recognition.FunctionGraphBuilder.BuildCurvePointMarker("y = x^2", 2, 0, 0, 460, 380, "M");
        Assert.Contains(curvePt, e => e is TextElement t && t.Text.StartsWith("M(2; 4)"));

        var roots = BHT.AI.Recognition.FunctionGraphBuilder.BuildRootsElements("y = x^2 - 1", 0, 0, 460, 380, 6);
        Assert.Contains(roots, e => e is TextElement t && t.Text.StartsWith("N1(-1"));
        Assert.Contains(roots, e => e is TextElement t && t.Text.StartsWith("N2(1"));

        var yInt = BHT.AI.Recognition.FunctionGraphBuilder.BuildYInterceptElements("y = 2x + 3", 0, 0, 460, 380);
        Assert.Contains(yInt, e => e is TextElement t && t.Text.StartsWith("Oy(0; 3)"));
    }

    [Fact]
    public async Task DefaultsAndStrictAiDrawing_MeetRequirements()
    {
        // 1. Default pen thickness is 1.0 px
        var stroke = new StrokeData();
        Assert.Equal(1.0, stroke.Thickness, 4);
        var settings = new BHT.Settings.AppSettings();
        Assert.Equal(1.0, settings.FavoritePens[0].Thickness, 4);

        // 2. Circle supports ShowCenter, CenterLabel, ShowRadius and renders cleanly
        var circle = new ShapeElement
        {
            ShapeKind = ShapeKind.Circle,
            X = 50, Y = 50, Width = 120, Height = 120,
            ShowCenter = true, CenterLabel = "I", ShowRadius = true,
            LineDashPattern = "DashDot"
        };
        var cloned = Assert.IsType<ShapeElement>(circle.Clone());
        Assert.True(cloned.ShowCenter);
        Assert.Equal("I", cloned.CenterLabel);
        Assert.True(cloned.ShowRadius);
        Assert.Equal("DashDot", cloned.LineDashPattern);

        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
            ShapeRenderer.RenderShape(dc, cloned);

        // 3. Strict AI drawing: triangle MNP without altitude does NOT invent "H" or dashed altitude
        var ai = new BHT.AI.Recognition.TeachingAssistantService();
        var doc = new BoardDocument();
        var triOnly = await ai.AskAiAndDrawAsync("Cho tam giác MNP vuông tại M", doc, 100, 100);
        var labels = triOnly.DrawnElements.OfType<TextElement>().Select(t => t.Text).ToList();
        Assert.Contains("M", labels);
        Assert.Contains("N", labels);
        Assert.Contains("P", labels);
        Assert.DoesNotContain("H", labels);
        Assert.DoesNotContain("A", labels);

        // Strict AI drawing: parallelogram ABCD without diagonals/center does NOT invent O or dashed AC/BD
        var paraOnly = await ai.AskAiAndDrawAsync("Cho hình bình hành ABCD", doc, 100, 100);
        Assert.DoesNotContain(paraOnly.DrawnElements.OfType<TextElement>(), t => t.Text == "O");
        Assert.DoesNotContain(paraOnly.DrawnElements.OfType<ShapeElement>(), s => s.IsDashed);
    }

    [Fact]
    public void GraphV110_AsymmetricBoundsTickStepsPointConnector_And_RowAlignment_WorkAccurately()
    {
        var pts = new List<GraphPointSpec>
        {
            new() { Label = "A", X = 0, Y = 0 },
            new() { Label = "B", X = 2, Y = 20 },
            new() { Label = "C", X = 4, Y = 40 }
        };
        var items = BHT.AI.Recognition.FunctionGraphBuilder.BuildMultiGraphElements(
            new[] { ("y = 10x", "#FF1D4ED8") },
            50, 80, 500, 400, 10, 3.0,
            true, true, true, 32, false,
            0, 10, "#FF1E293B", 2.2, 1.0, "Solid",
            0, 50, 2, 10, pts, "Smooth", "#FF7C3AED");

        var axis = Assert.Single(items.OfType<ShapeElement>(), s => s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.True(axis.AxisUseExplicitBounds);
        Assert.Equal(0, axis.GraphXMin, 6);
        Assert.Equal(10, axis.GraphXMax, 6);
        Assert.Equal(0, axis.AxisYMin, 6);
        Assert.Equal(50, axis.AxisYMax, 6);
        Assert.Equal(2, axis.AxisTickStepX, 6);
        Assert.Equal(10, axis.AxisTickStepY, 6);
        Assert.Equal("Smooth", axis.GraphConnectPointsMode);
        Assert.Equal(3, axis.GraphPoints.Count);

        var map = BHT.AI.Recognition.GraphAxisMapping.FromAxis(axis);
        double wx = map.ToWorldX(4);
        double wy = map.ToWorldY(20);
        var (mx, my) = map.ToMath(wx, wy);
        Assert.Equal(4.0, mx, 6);
        Assert.Equal(20.0, my, 6);

        // Verify point dots + smooth curve + asymmetric axis render cleanly
        Assert.True(items.OfType<ShapeElement>().Count(s => s.ShapeKind == ShapeKind.Circle) == 3);
        Assert.True(items.OfType<ShapeElement>().Count(s => s.ShapeKind == ShapeKind.Curve) >= 2);
        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
            ShapeRenderer.RenderShape(dc, axis);

        // Verify Vietnamese FormC normalization & straight row snapping
        string decomposed = "Tie\u0302\u0301ng   Vie\u0323\u0302t  \n  tha\u0306\u0309ng ha\u0300ng";
        string clean = BHT.AI.Handwriting.VietnameseHandwritingRecognizer.NormalizeVietnameseText(decomposed);
        Assert.DoesNotContain("   ", clean);
        Assert.True(clean.IsNormalized(System.Text.NormalizationForm.FormC));

        var existing = new List<BoardElement>
        {
            new TextElement { X = 120, Y = 100, Width = 200, Height = 36, FontSize = 26, Text = "Dòng 1" }
        };
        var nextBlock = BHT.AI.Handwriting.HandwritingBeautifierService.BuildAlignedTypedRowElements(
            "Dòng 2\nDòng 3", 142, 144, "#FF111827", "Segoe UI", 26);
        BHT.AI.Handwriting.HandwritingRowAligner.SnapTypedBlockToExistingRows(nextBlock, existing, 26);
        Assert.Equal(2, nextBlock.Count);
        Assert.Equal(120.0, nextBlock[0].X, 4);
        Assert.Equal(120.0, nextBlock[1].X, 4);
        Assert.True(nextBlock[1].Y > nextBlock[0].Y);
        Assert.Equal(Math.Round(nextBlock[0].Y - 100.0, 2), Math.Round(nextBlock[1].Y - nextBlock[0].Y, 2));
    }
}
