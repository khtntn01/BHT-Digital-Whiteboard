using System.Windows.Media;
using BHT.AI.Recognition;
using BHT.Core.Models;
using BHT.DrawingTools;
using BHT.InkEngine;

namespace BHT.Tests;

public class V1103FeatureTests
{
    [Fact]
    public async Task AiStrictDraw_NeverAddsUnrequestedAuxiliariesOrLabels()
    {
        var ta = new TeachingAssistantService();
        var doc = new BoardDocument();

        // 1. "Cho hình chóp S.ABCD" -> MUST NOT draw diagonals AC, BD, altitude SO, or center O
        var resPyramid = await ta.AskAiAndDrawAsync("Cho hình chóp S.ABCD", doc, 100, 100);
        var s3d = Assert.Single(resPyramid.DrawnElements.OfType<Solid3DElement>());
        Assert.False(s3d.ShowAuxiliaryLines);

        var bakedMinimal = Solid3DRenderer.BakeToElements(s3d);
        var bakedLabels = bakedMinimal.OfType<TextElement>().Select(t => t.Text).ToList();
        Assert.DoesNotContain("O", bakedLabels);
        Assert.Equal(8, bakedMinimal.OfType<ShapeElement>().Count()); // 4 base + 4 lateral edges ONLY

        // 2. "Cho tứ diện MNPQ" (no dot) -> MUST use M, N, P, Q and omit BM / SG / G
        var resTet = await ta.AskAiAndDrawAsync("Cho tứ diện MNPQ", doc, 100, 100);
        var s3Tet = Assert.Single(resTet.DrawnElements.OfType<Solid3DElement>());
        Assert.False(s3Tet.ShowAuxiliaryLines);
        Assert.Equal("M", s3Tet.LabelOverrides["S"]);
        Assert.Equal("N", s3Tet.LabelOverrides["A"]);
        Assert.Equal("P", s3Tet.LabelOverrides["B"]);
        Assert.Equal("Q", s3Tet.LabelOverrides["C"]);
        var bakedTet = Solid3DRenderer.BakeToElements(s3Tet);
        Assert.Equal(6, bakedTet.OfType<ShapeElement>().Count()); // 6 tetrahedron edges ONLY
        Assert.DoesNotContain(bakedTet.OfType<TextElement>(), t => t.Text == "G");

        // 3. Explicit "Cho hình chóp đều S.ABCD có đường cao SO" -> DOES draw auxiliaries
        var resFull = await ta.AskAiAndDrawAsync("Cho hình chóp đều S.ABCD có đường cao SO", doc, 100, 100);
        var s3dFull = Assert.Single(resFull.DrawnElements.OfType<Solid3DElement>());
        Assert.True(s3dFull.ShowAuxiliaryLines);
        var bakedFull = Solid3DRenderer.BakeToElements(s3dFull);
        Assert.True(bakedFull.OfType<ShapeElement>().Count() > 8);
        Assert.Contains(bakedFull.OfType<TextElement>(), t => t.Text == "O");

        // 4. "Vẽ tam giác MNP" -> 3 edges + M, N, P ONLY (no altitude H)
        var resTri = await ta.AskAiAndDrawAsync("Vẽ tam giác MNP", doc, 50, 50);
        Assert.Equal(3, resTri.DrawnElements.OfType<ShapeElement>().Count());
        var triTexts = resTri.DrawnElements.OfType<TextElement>().Select(t => t.Text).ToList();
        Assert.Equal(new[] { "M", "N", "P" }, triTexts);

        // 5. "Vẽ thấu kính hội tụ" -> lens ONLY (not full LensObjectImage with arrow AB)
        var resLens = await ta.AskAiAndDrawAsync("Vẽ thấu kính hội tụ", doc, 50, 50);
        Assert.DoesNotContain(resLens.DrawnElements.OfType<TextElement>(), t => t.Text == "A" || t.Text == "B");
    }

    [Fact]
    public async Task AiSurgicalEdit_ModifiesOnlyRequestedEdgeOrPropertyAndPreservesRest()
    {
        var ta = new TeachingAssistantService();
        var doc = new BoardDocument();

        // Start with bare triangle MNP
        var initial = await ta.AskAiAndDrawAsync("Vẽ tam giác MNP", doc, 100, 100);
        var origElements = initial.DrawnElements;
        string origBcColor = ((ShapeElement)origElements[1]).StrokeColorHex;
        double origAcX = ((ShapeElement)origElements[2]).X;

        // Ask ONLY to color edge MN red
        var edited = await ta.EditAiDrawnElementsAsync("tô đỏ cạnh MN", origElements, 100, 100);
        Assert.Equal(origElements.Count, edited.DrawnElements.Count);

        var segMn = (ShapeElement)edited.DrawnElements[0];
        var segNp = (ShapeElement)edited.DrawnElements[1];
        var segMp = (ShapeElement)edited.DrawnElements[2];
        Assert.Equal("#FFDC2626", segMn.StrokeColorHex);
        Assert.Equal(origBcColor, segNp.StrokeColorHex); // untouched!
        Assert.Equal(origAcX, segMp.X, 4); // untouched coordinate!

        // Cloud surgical delta JSON patch preserves existing element IDs, bounds, and untouched properties
        var solid = GeometryAndPhysicsDiagramBuilder.CreateSolid3D(Solid3DKind.PyramidSquareRegular, 150, 180, 1.0, "#FF1E293B", 2.8);
        solid.YawDegrees = 42;
        solid.LabelOverrides["A"] = "K";
        string patchJson = """
        {
          "summary": "Đổi màu cạnh SA sang xanh lá",
          "patchSolid3D": {
            "edgeStyles": { "SA": { "colorHex": "#FF059669" } }
          }
        }
        """;
        var patched = CloudAiDiagramClient.ApplyStructuredEditPatchJson(patchJson, new BoardElement[] { solid }, 0, 0);
        var outSolid = Assert.Single(patched.Elements.OfType<Solid3DElement>());
        Assert.Equal(solid.Id, outSolid.Id);
        Assert.Equal(150, outSolid.X, 3);
        Assert.Equal(180, outSolid.Y, 3);
        Assert.Equal(42, outSolid.YawDegrees, 3);
        Assert.Equal("K", outSolid.LabelOverrides["A"]);
        Assert.Equal("#FF059669", outSolid.EdgeStyles["SA"].ColorHex);
    }

    [Fact]
    public void Solid3D_SupportsCustomThreeAxisRotationBeyond75Degrees()
    {
        var s3d = GeometryAndPhysicsDiagramBuilder.CreateSolid3D(Solid3DKind.Cuboid, 80, 90, 1.0, "#FF1E293B", 2.6);
        s3d.YawDegrees = 135;
        s3d.PitchDegrees = -110; // Beyond old [-75..75] cap!
        s3d.RollDegrees = 48;

        var cloned = Assert.IsType<Solid3DElement>(s3d.Clone());
        Assert.Equal(135, cloned.YawDegrees, 3);
        Assert.Equal(-110, cloned.PitchDegrees, 3);
        Assert.Equal(48, cloned.RollDegrees, 3);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            Solid3DRenderer.RenderSolid(dc, cloned);
        }

        // Changing RollDegrees visibly alters projected 2D coordinates
        var baseLine = Solid3DRenderer.BakeToElements(s3d).OfType<ShapeElement>().First();
        s3d.RollDegrees = 0;
        var unrolledLine = Solid3DRenderer.BakeToElements(s3d).OfType<ShapeElement>().First();
        Assert.NotEqual(Math.Round(baseLine.X, 2), Math.Round(unrolledLine.X, 2));
    }

    [Fact]
    public void BoardCanvasController_Supports3DFreeRotateModeToggle()
    {
        Exception? ex = null;
        var th = new Thread(() =>
        {
            try
            {
                var surface = new WhiteboardInkSurface();
                surface.BindPage(new BoardPage(), new BHT.Core.UndoRedo.UndoRedoManager());
                var ctrl = new BoardCanvasController(surface);
                Assert.False(ctrl.Is3DFreeRotateMode);
                ctrl.Is3DFreeRotateMode = true;
                Assert.True(ctrl.Is3DFreeRotateMode);
            }
            catch (Exception e) { ex = e; }
        });
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        th.Join();
        Assert.Null(ex);
    }
}
