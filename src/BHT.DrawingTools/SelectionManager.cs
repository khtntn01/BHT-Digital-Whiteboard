using System.Windows;
using System.Windows.Media;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.Core.UndoRedo;

namespace BHT.DrawingTools;

public sealed class SelectionClipboard
{
    public List<StrokeData> Strokes { get; } = new();
    public List<BoardElement> Elements { get; } = new();
    public bool HasContent => Strokes.Count > 0 || Elements.Count > 0;
}

public sealed class SelectionManager
{
    public HashSet<Guid> SelectedStrokeIds { get; } = new();
    public HashSet<Guid> SelectedElementIds { get; } = new();
    public SelectionClipboard Clipboard { get; } = new();

    public bool HasSelection => SelectedStrokeIds.Count > 0 || SelectedElementIds.Count > 0;

    public void Clear()
    {
        SelectedStrokeIds.Clear();
        SelectedElementIds.Clear();
    }

    public WorldRect GetSelectionBounds(BoardPage page)
    {
        WorldRect rect = WorldRect.Empty;
        foreach (var s in page.Strokes)
        {
            if (SelectedStrokeIds.Contains(s.Id))
                rect = WorldRect.Union(rect, s.Bounds);
        }
        foreach (var e in page.Elements)
        {
            if (SelectedElementIds.Contains(e.Id))
                rect = WorldRect.Union(rect, e.Bounds);
        }
        return rect;
    }

    public bool HitTestAndSelect(BoardPage page, double wx, double wy, bool additive = false)
    {
        if (!additive) Clear();

        // Check elements top-down first
        for (int i = page.Elements.Count - 1; i >= 0; i--)
        {
            var el = page.Elements[i];
            bool hit = el is ShapeElement sh
                ? ShapeRenderer.HitTest(sh, wx, wy, 10)
                : el.Bounds.Inflate(6).Contains(wx, wy);

            if (hit)
            {
                SelectElementWithGroup(page, el);
                return true;
            }
        }

        // Check strokes top-down
        for (int i = page.Strokes.Count - 1; i >= 0; i--)
        {
            var s = page.Strokes[i];
            if (StrokeMath.DoesStrokeIntersectCircle(s, wx, wy, 10))
            {
                SelectStrokeWithGroup(page, s);
                return true;
            }
        }

        return false;
    }

    private void SelectElementWithGroup(BoardPage page, BoardElement target)
    {
        SelectedElementIds.Add(target.Id);
        if (target.GroupId is Guid gid)
            ExpandGroup(page, gid);
    }

    private void SelectStrokeWithGroup(BoardPage page, StrokeData target)
    {
        SelectedStrokeIds.Add(target.Id);
        if (target.GroupId is Guid gid)
            ExpandGroup(page, gid);
    }

    private void ExpandGroup(BoardPage page, Guid groupId)
    {
        foreach (var el in page.Elements)
            if (el.GroupId == groupId) SelectedElementIds.Add(el.Id);
        foreach (var st in page.Strokes)
            if (st.GroupId == groupId) SelectedStrokeIds.Add(st.Id);
    }

    public Guid? GroupSelected(BoardPage page)
    {
        int total = SelectedElementIds.Count + SelectedStrokeIds.Count;
        if (total < 2) return null;
        Guid gid = Guid.NewGuid();
        foreach (var el in page.Elements)
            if (SelectedElementIds.Contains(el.Id)) el.GroupId = gid;
        foreach (var st in page.Strokes)
            if (SelectedStrokeIds.Contains(st.Id)) st.GroupId = gid;
        return gid;
    }

    public int UngroupSelected(BoardPage page)
    {
        int count = 0;
        var gids = new HashSet<Guid>();
        foreach (var el in page.Elements)
            if (SelectedElementIds.Contains(el.Id) && el.GroupId is Guid g) gids.Add(g);
        foreach (var st in page.Strokes)
            if (SelectedStrokeIds.Contains(st.Id) && st.GroupId is Guid g) gids.Add(g);

        foreach (var el in page.Elements)
            if (el.GroupId is Guid g && gids.Contains(g)) { el.GroupId = null; count++; }
        foreach (var st in page.Strokes)
            if (st.GroupId is Guid g && gids.Contains(g)) { st.GroupId = null; count++; }
        return count;
    }

    public bool HasGroupedSelection(BoardPage page) =>
        page.Elements.Any(e => SelectedElementIds.Contains(e.Id) && e.GroupId != null) ||
        page.Strokes.Any(s => SelectedStrokeIds.Contains(s.Id) && s.GroupId != null);

    public void SelectInRect(BoardPage page, WorldRect rect, bool additive = false)
    {
        if (!additive) Clear();
        var touchedGroups = new HashSet<Guid>();
        foreach (var s in page.Strokes)
        {
            if (s.Bounds.Intersects(rect))
            {
                SelectedStrokeIds.Add(s.Id);
                if (s.GroupId is Guid gid) touchedGroups.Add(gid);
            }
        }
        foreach (var e in page.Elements)
        {
            if (e.Bounds.Intersects(rect))
            {
                SelectedElementIds.Add(e.Id);
                if (e.GroupId is Guid gid) touchedGroups.Add(gid);
            }
        }
        foreach (var gid in touchedGroups)
            ExpandGroup(page, gid);
    }

    public void TranslateSelection(BoardPage page, double dx, double dy)
    {
        foreach (var s in page.Strokes)
        {
            if (SelectedStrokeIds.Contains(s.Id))
                s.Translate(dx, dy);
        }
        foreach (var e in page.Elements)
        {
            if (SelectedElementIds.Contains(e.Id) && !e.IsLocked)
            {
                e.X += dx;
                e.Y += dy;
                if (e is ShapeElement sh && sh.ControlPoints.Count > 0)
                {
                    for (int i = 0; i < sh.ControlPoints.Count; i++)
                    {
                        var p = sh.ControlPoints[i];
                        sh.ControlPoints[i] = p with { X = p.X + dx, Y = p.Y + dy };
                    }
                }
            }
        }
    }

    public void ScaleSelection(BoardPage page, double anchorX, double anchorY, double sx, double sy)
    {
        foreach (var s in page.Strokes)
        {
            if (SelectedStrokeIds.Contains(s.Id))
                s.ScaleAround(anchorX, anchorY, sx, sy);
        }
        foreach (var e in page.Elements)
        {
            if (SelectedElementIds.Contains(e.Id) && !e.IsLocked)
            {
                e.X = anchorX + (e.X - anchorX) * sx;
                e.Y = anchorY + (e.Y - anchorY) * sy;
                e.Width = Math.Max(8, e.Width * sx);
                e.Height = Math.Max(8, e.Height * sy);
                if (e is ShapeElement sh && sh.ControlPoints.Count > 0)
                {
                    for (int i = 0; i < sh.ControlPoints.Count; i++)
                    {
                        var p = sh.ControlPoints[i];
                        sh.ControlPoints[i] = p with
                        {
                            X = anchorX + (p.X - anchorX) * sx,
                            Y = anchorY + (p.Y - anchorY) * sy
                        };
                    }
                }
            }
        }
    }

    public void CopySelection(BoardPage page)
    {
        Clipboard.Strokes.Clear();
        Clipboard.Elements.Clear();

        foreach (var s in page.Strokes)
        {
            if (SelectedStrokeIds.Contains(s.Id))
                Clipboard.Strokes.Add(s.Clone(newId: true));
        }
        foreach (var e in page.Elements)
        {
            if (SelectedElementIds.Contains(e.Id))
                Clipboard.Elements.Add(e.Clone(newId: true));
        }
    }

    public void CutSelection(BoardPage page, UndoRedoManager undoRedo)
    {
        CopySelection(page);
        DeleteSelection(page, undoRedo);
    }

    public void Paste(BoardPage page, UndoRedoManager undoRedo, double offsetX = 24, double offsetY = 24)
    {
        if (!Clipboard.HasContent) return;
        Clear();

        var cmds = new List<IUndoableCommand>();
        var newStrokes = new List<StrokeData>();
        foreach (var s in Clipboard.Strokes)
        {
            var copy = s.Clone(newId: true);
            copy.Translate(offsetX, offsetY);
            newStrokes.Add(copy);
            SelectedStrokeIds.Add(copy.Id);
        }
        if (newStrokes.Count > 0)
            cmds.Add(new ReplaceStrokesCommand(page, Array.Empty<StrokeData>(), newStrokes, "Dán nét bút"));

        foreach (var e in Clipboard.Elements)
        {
            var copy = e.Clone(newId: true);
            copy.X += offsetX;
            copy.Y += offsetY;
            if (copy is ShapeElement sh)
            {
                for (int i = 0; i < sh.ControlPoints.Count; i++)
                    sh.ControlPoints[i] = sh.ControlPoints[i] with { X = sh.ControlPoints[i].X + offsetX, Y = sh.ControlPoints[i].Y + offsetY };
            }
            SelectedElementIds.Add(copy.Id);
            cmds.Add(new AddElementCommand(page, copy, "Dán đối tượng"));
        }

        if (cmds.Count > 0)
            undoRedo.ExecuteCommand(new CompositeCommand("Dán đối tượng", cmds));
    }

    public void DeleteSelection(BoardPage page, UndoRedoManager undoRedo)
    {
        if (!HasSelection) return;
        var cmds = new List<IUndoableCommand>();

        var remStrokes = page.Strokes.Where(s => SelectedStrokeIds.Contains(s.Id)).ToList();
        if (remStrokes.Count > 0)
            cmds.Add(new ReplaceStrokesCommand(page, remStrokes, Array.Empty<StrokeData>(), "Xóa nét đã chọn"));

        var remElements = page.Elements.Where(e => SelectedElementIds.Contains(e.Id)).ToList();
        if (remElements.Count > 0)
            cmds.Add(new RemoveElementsCommand(page, remElements));

        if (cmds.Count > 0)
            undoRedo.ExecuteCommand(new CompositeCommand("Xóa đối tượng đã chọn", cmds));

        Clear();
    }

    public void RecolorSelection(BoardPage page, string colorHex)
    {
        foreach (var s in page.Strokes)
        {
            if (SelectedStrokeIds.Contains(s.Id))
                s.ColorHex = colorHex;
        }
        foreach (var e in page.Elements)
        {
            if (!SelectedElementIds.Contains(e.Id)) continue;
            if (e is ShapeElement sh) sh.StrokeColorHex = colorHex;
            else if (e is Solid3DElement s3d) s3d.StrokeColorHex = colorHex;
            else if (e is TextElement te) te.ColorHex = colorHex;
            else if (e is MathElement me) me.ColorHex = colorHex;
        }
    }

    public void RenderSelectionOverlay(DrawingContext dc, BoardPage page, double zoom)
    {
        var bounds = GetSelectionBounds(page);
        if (bounds.IsEmpty) return;

        var boxPen = new Pen(new SolidColorBrush(Color.FromRgb(37, 99, 235)), 1.6 / zoom)
        {
            DashStyle = DashStyles.Dash
        };
        boxPen.Freeze();
        var fill = new SolidColorBrush(Color.FromArgb(16, 59, 130, 246));
        fill.Freeze();

        var rect = new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        dc.DrawRectangle(fill, boxPen, rect);

        // Draw 8 resize handles (4 corners + 4 edge midpoints)
        double hs = 8.0 / zoom;
        var handlePen = new Pen(Brushes.RoyalBlue, 1.4 / zoom);
        handlePen.Freeze();
        double cx = rect.Left + rect.Width * 0.5;
        double cy = rect.Top + rect.Height * 0.5;
        Point[] handles =
        {
            new(rect.Left, rect.Top),
            new(rect.Right, rect.Top),
            new(rect.Right, rect.Bottom),
            new(rect.Left, rect.Bottom),
            new(cx, rect.Top),
            new(rect.Right, cy),
            new(cx, rect.Bottom),
            new(rect.Left, cy)
        };
        foreach (var h in handles)
        {
            dc.DrawRectangle(Brushes.White, handlePen, new Rect(h.X - hs * 0.5, h.Y - hs * 0.5, hs, hs));
        }

        // Draw 3D Orbit Rotation handle if a single Solid3DElement is selected
        if (SelectedElementIds.Count == 1 &&
            page.Elements.FirstOrDefault(e => SelectedElementIds.Contains(e.Id)) is Solid3DElement)
        {
            double stemTop = rect.Top - 28.0 / zoom;
            var orbitPen = new Pen(new SolidColorBrush(Color.FromRgb(124, 58, 237)), 1.8 / zoom);
            orbitPen.Freeze();
            dc.DrawLine(orbitPen, new Point(cx, rect.Top), new Point(cx, stemTop));
            double r = 12.0 / zoom;
            var badgeBg = new SolidColorBrush(Color.FromRgb(245, 243, 255));
            badgeBg.Freeze();
            dc.DrawEllipse(badgeBg, orbitPen, new Point(cx, stemTop), r, r);
            var ft = new FormattedText("3D", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 9.5 / zoom, new SolidColorBrush(Color.FromRgb(109, 40, 217)), 1.0);
            dc.DrawText(ft, new Point(cx - ft.Width * 0.5, stemTop - ft.Height * 0.5));
        }
    }
}
