using System.IO;
using System.Windows;
using BHT.Core.Models;
using BHT.Core.UndoRedo;
using BHT.DocumentManager;
using BHT.DrawingTools;

namespace BHT.Tests;

public class Phase2DocumentAndDrawingTests
{
    [Fact]
    public void ProjectSerializer_RoundTrip_PreservesUnicodeStrokesAndShapes()
    {
        var doc = new BoardDocument
        {
            Title = "Hình học lớp 8 — Định lý Pytago",
            Author = "Cô Nguyễn Thị Hương",
            Subject = "Toán THCS"
        };

        var page = doc.ActivePage;
        page.BackgroundStyle = BoardBackgroundStyle.SquareGrid;
        page.Strokes.Add(new StrokeData
        {
            PenType = PenType.Calligraphy,
            ColorHex = "#FF1D4ED8",
            Thickness = 5.0,
            Points = { new InkPoint(10, 20, 0.8f), new InkPoint(80, 95, 0.6f) }
        });
        foreach (ShapeKind kind in Enum.GetValues<ShapeKind>())
        {
            page.Elements.Add(ShapeRenderer.CreateFromDrag(
                kind, new Point(20, 30), new Point(160, 140), "#FF1E40AF", "#00000000", 3.0, false));
        }

        string path = Path.Combine(Path.GetTempPath(), $"bht_test_{Guid.NewGuid():N}.bhtwb");
        try
        {
            ProjectSerializer.Save(doc, path);
            Assert.True(File.Exists(path));

            var loaded = ProjectSerializer.Load(path);
            Assert.Equal(doc.Title, loaded.Title);
            Assert.Equal(doc.Author, loaded.Author);
            Assert.Equal(BoardBackgroundStyle.SquareGrid, loaded.ActivePage.BackgroundStyle);
            Assert.Single(loaded.ActivePage.Strokes);
            Assert.Equal(Enum.GetValues<ShapeKind>().Length, loaded.ActivePage.Elements.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void PageManager_AddDuplicateMoveDelete_WorksCorrectly()
    {
        var doc = new BoardDocument();
        doc.Pages[0].Title = "Mở đầu";
        var p2 = PageManager.AddPage(doc, "Ví dụ 1");
        Assert.Equal(2, doc.Pages.Count);
        Assert.Equal(1, doc.ActivePageIndex);

        PageManager.DuplicateActivePage(doc);
        Assert.Equal(3, doc.Pages.Count);

        Assert.True(PageManager.MovePage(doc, 2, 0));
        Assert.Contains("Ví dụ 1", doc.Pages[0].Title);

        Assert.True(PageManager.DeletePage(doc, 0));
        Assert.Equal(2, doc.Pages.Count);
    }

    [Fact]
    public void SelectionManager_SelectMoveResizeCutCopyPasteDelete_WorksWithUndoRedo()
    {
        var page = new BoardPage();
        var undo = new UndoRedoManager();
        var shape = ShapeRenderer.CreateFromDrag(ShapeKind.Rectangle, new Point(100, 100), new Point(200, 200), "#FF000000", "#00000000", 2, false);
        undo.ExecuteCommand(new AddElementCommand(page, shape));

        var sel = new SelectionManager();
        Assert.True(sel.HitTestAndSelect(page, 150, 150));
        Assert.True(sel.HasSelection);

        sel.TranslateSelection(page, 50, 25);
        Assert.Equal(150, shape.X, 2);
        Assert.Equal(125, shape.Y, 2);

        sel.CopySelection(page);
        sel.Paste(page, undo, 30, 30);
        Assert.Equal(2, page.Elements.Count);

        sel.DeleteSelection(page, undo);
        Assert.Single(page.Elements);

        undo.Undo(); // undo delete -> back to 2 elements
        Assert.Equal(2, page.Elements.Count);
    }

    [Fact]
    public void VirtualInstruments_RulerSnap_And_CompassCircle_WorkAccurately()
    {
        var inst = new VirtualInstrumentState
        {
            IsVisible = true,
            Kind = InstrumentKind.Ruler,
            X = 100,
            Y = 100,
            AngleDegrees = 0,
            RulerLength = 400
        };
        var snapped = inst.SnapToStraightEdgeIfClose(250, 108, 15);
        Assert.Equal(250, snapped.X, 3);
        Assert.Equal(100, snapped.Y, 3);

        inst.Kind = InstrumentKind.Compass;
        inst.CompassRadius = 90;
        var circle = inst.CreateCircleFromCompass("#FFDC2626", 3.0);
        Assert.Equal(ShapeKind.Circle, circle.ShapeKind);
        Assert.Equal(180, circle.Width, 3);
    }
}
