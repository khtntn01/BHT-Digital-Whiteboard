using System.IO;
using System.Windows;
using System.Windows.Media;
using BHT.AI.Handwriting;
using BHT.AI.Recognition;
using BHT.Core.Models;
using BHT.DrawingTools;
using BHT.InkEngine;
using BHT.Settings;

namespace BHT.Tests;

public class V1102FeatureTests
{
    [Fact]
    public void ArrowStyles_AllModesRenderCleanly_AndApplyToLineDashedLineArrow()
    {
        string[] styles = { "None", "Triangle", "OpenV", "Stealth", "Dot", "OpenDot", "Bar" };
        ShapeKind[] lineKinds = { ShapeKind.Line, ShapeKind.DashedLine, ShapeKind.Arrow };

        // Backwards compatibility checks
        var plainLine = new ShapeElement { ShapeKind = ShapeKind.Line };
        Assert.Equal("None", ShapeRenderer.ResolveArrowStyle(plainLine, isEnd: false));
        Assert.Equal("None", ShapeRenderer.ResolveArrowStyle(plainLine, isEnd: true));

        var legacyArrow = new ShapeElement { ShapeKind = ShapeKind.Arrow, ShowArrowAtStart = true };
        Assert.Equal("Triangle", ShapeRenderer.ResolveArrowStyle(legacyArrow, isEnd: false));
        Assert.Equal("Triangle", ShapeRenderer.ResolveArrowStyle(legacyArrow, isEnd: true));

        foreach (var kind in lineKinds)
        {
            var inspected = ObjectInspectorService.Inspect(
                new[] { new ShapeElement { ShapeKind = kind } },
                Array.Empty<StrokeData>());
            Assert.True(inspected.ShowShapeLineMetrics);
            Assert.True(inspected.ShowShapeArrowExtra);

            foreach (var startStyle in styles)
            {
                foreach (var endStyle in styles)
                {
                    var shape = new ShapeElement
                    {
                        ShapeKind = kind,
                        ControlPoints = { new InkPoint(10, 20), new InkPoint(180, 90) },
                        ArrowStartStyle = startStyle,
                        ArrowEndStyle = endStyle,
                        ArrowHeadSize = 14.0
                    };
                    Assert.Equal(startStyle, ShapeRenderer.ResolveArrowStyle(shape, isEnd: false));
                    Assert.Equal(endStyle, ShapeRenderer.ResolveArrowStyle(shape, isEnd: true));

                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen())
                    {
                        ShapeRenderer.RenderShape(dc, shape);
                    }
                }
            }
        }
    }

    [Fact]
    public void SpecialPoints_GraphPointVisibility_OriginO_And_2DShapes()
    {
        var points = new List<GraphPointSpec>
        {
            new() { Label = "A", X = 1, Y = 2, IsVisible = true },
            new() { Label = "B", X = 3, Y = 4, IsVisible = false }
        };

        var items = FunctionGraphBuilder.BuildMultiGraphElements(
            Array.Empty<(string, string)>(),
            worldX: 50,
            worldY: 50,
            width: 460,
            height: 380,
            points: points,
            connectPointsMode: "Polyline",
            showOriginLabel: false);

        var axis = Assert.Single(items.OfType<ShapeElement>(), s => s.ShapeKind == ShapeKind.CoordinateAxis);
        Assert.False(axis.ShowOriginLabel);
        Assert.Equal(2, axis.GraphPoints.Count);
        Assert.False(axis.GraphPoints[1].IsVisible);

        // Visible point A produces its marker label; hidden point B does not draw its marker label
        var texts = items.OfType<TextElement>().Select(t => t.Text).ToList();
        Assert.Contains(texts, t => t.StartsWith("A(", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, t => t.StartsWith("B(", StringComparison.Ordinal));

        // Connected polyline curve still connects both A and B coordinates
        Assert.Contains(items.OfType<ShapeElement>(), s => s.ShapeKind == ShapeKind.Curve && s.ControlPoints.Count >= 2);

        // Polygon/Triangle expose ShowShapeSpecialPoints and render without error
        var tri = new ShapeElement
        {
            ShapeKind = ShapeKind.Triangle,
            X = 10,
            Y = 10,
            Width = 140,
            Height = 120,
            ShowSpecialPoints = true
        };
        var triState = ObjectInspectorService.Inspect(new[] { tri }, Array.Empty<StrokeData>());
        Assert.True(triState.ShowShapeSpecialPoints);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            ShapeRenderer.RenderShape(dc, axis);
            ShapeRenderer.RenderShape(dc, tri);
        }
    }

    [Fact]
    public void BoardCanvasController_DefaultsToNullShape_AndSelectsExistingObjectInsteadOfAdding()
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            try
            {
                var surface = new WhiteboardInkSurface();
                var page = new BoardPage();
                var existing = new ShapeElement
                {
                    ShapeKind = ShapeKind.Circle,
                    X = 100,
                    Y = 100,
                    Width = 120,
                    Height = 120
                };
                page.Elements.Add(existing);
                surface.BindPage(page, new BHT.Core.UndoRedo.UndoRedoManager());

                var ctrl = new BoardCanvasController(surface);
                // Opening Hình toán (Geometry) must have NO active shape chosen by default
                Assert.Null(ctrl.ActiveShapeKind);

                // Even when a shape tool IS chosen, clicking an existing object selects it instead of adding
                ctrl.ActiveShapeKind = ShapeKind.Rectangle;
                surface.CurrentTool = ActiveTool.Shape;
                bool pickedExisting = ctrl.TrySelectExistingInShapeMode(160, 160, additive: false);
                Assert.True(pickedExisting);
                Assert.Single(ctrl.Selection.SelectedElementIds);
                Assert.Contains(existing.Id, ctrl.Selection.SelectedElementIds);
                Assert.Single(page.Elements); // Must NOT add a second element!
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(threadEx);
    }

    [Fact]
    public void Settings_DeleteFavoritePen_And_MigrateLegacyModelIdsAndDisableAutoConvert()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"bht_cfg_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            // Simulate legacy settings file on disk from v1.10.1
            string legacyJson = """
            {
              "AutoBeautifyEnabled": true,
              "GoogleModel": "gemini-3.8-flash",
              "OpenAiModel": "gpt-6.2-sol"
            }
            """;
            File.WriteAllText(Path.Combine(tempDir, "settings.json"), legacyJson);

            var svc = new SettingsService(tempDir);
            Assert.False(svc.Current.AutoBeautifyEnabled);
            Assert.Equal("gemini-2.5-flash", svc.Current.GoogleModel);
            Assert.Equal("gpt-4.1", svc.Current.OpenAiModel);

            // Deleting favorite pen must persist cleanly
            int initialCount = svc.Current.FavoritePens.Count;
            Assert.True(initialCount > 0);
            var deletedId = svc.Current.FavoritePens[0].Id;
            svc.Current.FavoritePens.RemoveAt(0);
            svc.Save();

            var reloaded = new SettingsService(tempDir);
            Assert.Equal(initialCount - 1, reloaded.Current.FavoritePens.Count);
            Assert.DoesNotContain(reloaded.Current.FavoritePens, p => p.Id == deletedId);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void HandwritingRecognition_ModernRescoring_Deskew_And_NormalizedModelDefaults()
    {
        Assert.Equal("gemini-2.5-flash", CloudAiDiagramClient.NormalizeGoogleModelId("gemini-3.8-flash"));
        Assert.Equal("gpt-4.1", CloudAiDiagramClient.NormalizeOpenAiModelId("gpt-6.2-sol"));
        Assert.Equal("gemini-2.5-pro", CloudAiDiagramClient.NormalizeGoogleModelId("gemini-2.5-pro"));

        // Dot-below evidence ("học") must promote accented candidate over bare unaccented top hypothesis ("hoc")
        string chosenBottom = VietnameseHandwritingRecognizer.SelectBestVietnameseCandidate(
            new[] { "hoc", "học", "hộc" },
            new WordDiacriticEvidence(TopMarkCount: 0, BottomDotCount: 1, CrossbarCount: 0));
        Assert.Equal("học", chosenBottom);

        // Top diacritic + crossbar evidence ("đường") must promote accented candidate over "duong"
        string chosenTop = VietnameseHandwritingRecognizer.SelectBestVietnameseCandidate(
            new[] { "duong", "đường", "dưỡng" },
            new WordDiacriticEvidence(TopMarkCount: 2, BottomDotCount: 0, CrossbarCount: 1));
        Assert.Equal("đường", chosenTop);

        // Deskew + jitter smoothing on slanted stroke keeps container valid and flattens bounding tilt
        var slanted = new List<StrokeData>
        {
            new()
            {
                Points =
                {
                    new InkPoint(50, 200, 0.5f),
                    new InkPoint(80, 192, 0.5f),
                    new InkPoint(110, 184, 0.5f),
                    new InkPoint(140, 176, 0.5f),
                    new InkPoint(170, 168, 0.5f),
                    new InkPoint(200, 160, 0.5f)
                }
            }
        };
        var deskewedContainer = VietnameseHandwritingRecognizer.BuildNormalizedInkStrokeContainer(slanted, deskewRadians: 0.26);
        var built = deskewedContainer.GetStrokes();
        Assert.Single(built);
        Assert.True(built[0].BoundingRect.Height < 25, "Deskewing should flatten tilted baseline stroke height");
    }
}
