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
}
