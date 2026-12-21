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
        Assert.Contains(grid, e => e is ShapeElement s && s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.True(grid.Count > 5);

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
    }
}
