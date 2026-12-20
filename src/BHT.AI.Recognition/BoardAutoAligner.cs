using BHT.Core.Models;

namespace BHT.AI.Recognition;

public static class BoardAutoAligner
{
    /// <summary>
    /// Automatically aligns board elements cleanly onto a structured row/column grid with uniform spacing.
    /// </summary>
    public static int AutoAlignElements(BoardPage page, IReadOnlyCollection<Guid>? selectedIds = null)
    {
        var targets = (selectedIds != null && selectedIds.Count > 0)
            ? page.Elements.Where(e => selectedIds.Contains(e.Id)).ToList()
            : page.Elements.Where(e => e is not PdfPageElement).ToList();

        if (targets.Count < 2) return 0;

        // Sort top-to-bottom, then cluster into rows
        var sorted = targets.OrderBy(e => e.Y).ToList();
        var rows = new List<List<BoardElement>>();
        foreach (var el in sorted)
        {
            var match = rows.FirstOrDefault(r => Math.Abs(r[0].Y - el.Y) < Math.Max(45, r[0].Height * 0.6));
            if (match != null) match.Add(el);
            else rows.Add(new List<BoardElement> { el });
        }

        double leftAnchor = Math.Round(targets.Min(e => e.X) / 16.0) * 16.0;
        double curY = Math.Round(targets.Min(e => e.Y) / 16.0) * 16.0;
        const double gapX = 24.0;
        const double gapY = 24.0;

        foreach (var row in rows)
        {
            row.Sort((a, b) => a.X.CompareTo(b.X));
            double curX = leftAnchor;
            double maxRowH = 0;

            foreach (var el in row)
            {
                double dx = curX - el.X;
                double dy = curY - el.Y;
                el.X = curX;
                el.Y = curY;

                if (el is ShapeElement sh && sh.ControlPoints.Count > 0)
                {
                    for (int i = 0; i < sh.ControlPoints.Count; i++)
                        sh.ControlPoints[i] = sh.ControlPoints[i] with
                        {
                            X = sh.ControlPoints[i].X + dx,
                            Y = sh.ControlPoints[i].Y + dy
                        };
                }

                curX += el.Width + gapX;
                if (el.Height > maxRowH) maxRowH = el.Height;
            }
            curY += maxRowH + gapY;
        }

        return targets.Count;
    }
}
