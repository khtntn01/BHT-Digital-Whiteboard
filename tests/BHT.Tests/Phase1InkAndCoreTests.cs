using System.IO;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.Core.UndoRedo;
using BHT.InkEngine;
using BHT.Settings;

namespace BHT.Tests;

public class Phase1InkAndCoreTests
{
    [Fact]
    public void InfiniteCanvasTransform_ScreenToWorld_And_ZoomAtPoint_AreConsistent()
    {
        var tf = new InfiniteCanvasTransform { PanX = 100, PanY = 50, Zoom = 2.0 };
        tf.ScreenToWorld(300, 250, out double wx, out double wy);
        Assert.Equal(100, wx, 4);
        Assert.Equal(100, wy, 4);

        // Zoom around (300, 250): world point under cursor must remain (100, 100)
        tf.ZoomAtScreenPoint(1.5, 300, 250);
        tf.ScreenToWorld(300, 250, out double wxAfter, out double wyAfter);
        Assert.Equal(wx, wxAfter, 4);
        Assert.Equal(wy, wyAfter, 4);
        Assert.Equal(3.0, tf.Zoom, 4);
    }

    [Fact]
    public void UndoRedo_AddAndReplaceStrokes_WorksDeterministically()
    {
        var page = new BoardPage();
        var mgr = new UndoRedoManager();
        var stroke = new StrokeData
        {
            Points = { new InkPoint(0, 0), new InkPoint(50, 0), new InkPoint(100, 0) }
        };

        mgr.ExecuteCommand(new AddStrokeCommand(page, stroke));
        Assert.Single(page.Strokes);
        Assert.True(mgr.CanUndo);

        Assert.True(mgr.Undo());
        Assert.Empty(page.Strokes);
        Assert.True(mgr.CanRedo);

        Assert.True(mgr.Redo());
        Assert.Single(page.Strokes);
    }

    [Fact]
    public void PartialEraser_SplitsHorizontalStrokeInMiddle()
    {
        var page = new BoardPage();
        var stroke = new StrokeData
        {
            Thickness = 2.0,
            Points =
            {
                new InkPoint(0, 0),
                new InkPoint(25, 0),
                new InkPoint(50, 0),
                new InkPoint(75, 0),
                new InkPoint(100, 0)
            }
        };
        page.Strokes.Add(stroke);

        var result = PartialEraserEngine.ErasePartial(page, 50, 0, 12);
        Assert.Single(result.Removed);
        Assert.Equal(2, result.Added.Count);
        Assert.True(result.Added[0].Points[^1].X < 45);
        Assert.True(result.Added[1].Points[0].X > 55);
    }

    [Fact]
    public void StrokeGeometryBuilder_GeneratesValidGeometriesForAllPenTypes()
    {
        foreach (PenType penType in Enum.GetValues<PenType>())
        {
            if (penType == PenType.LaserPointer) continue;
            var stroke = new StrokeData
            {
                PenType = penType,
                ColorHex = "#FF1E40AF",
                Thickness = 6.0,
                Points =
                {
                    new InkPoint(10, 10, 0.3f, 10, 0, 100),
                    new InkPoint(30, 25, 0.7f, 15, 5, 116),
                    new InkPoint(60, 40, 0.9f, 20, 10, 132),
                    new InkPoint(90, 20, 0.5f, 10, 0, 148)
                }
            };
            var geo = StrokeGeometryBuilder.BuildVariableWidthRibbon(stroke);
            Assert.NotNull(geo);
            Assert.False(geo!.Bounds.IsEmpty);
        }
    }

    [Fact]
    public void SettingsService_SavesAndLoadsVietnameseAndPenPresets()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "BHT_TestSettings_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new SettingsService(tempDir);
            svc.Current.Theme = AppTheme.Dark;
            svc.Current.StudentRoster.Add("Nguyễn Văn Ánh");
            svc.Save();

            var reloaded = new SettingsService(tempDir);
            Assert.Equal(AppTheme.Dark, reloaded.Current.Theme);
            Assert.Contains("Nguyễn Văn Ánh", reloaded.Current.StudentRoster);
            Assert.Equal(6, reloaded.Current.FavoritePens.Count);
            Assert.All(reloaded.Current.FavoritePens, p =>
                Assert.True(p.PenType is PenType.Regular or PenType.Fountain or PenType.Highlighter));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }
}
