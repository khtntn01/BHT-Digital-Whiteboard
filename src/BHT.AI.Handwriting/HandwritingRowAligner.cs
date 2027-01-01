using BHT.Core.Models;

namespace BHT.AI.Handwriting;

/// <summary>
/// Aligns converted typed text rows to straight baselines, left margins, or nearby existing typed text
/// so sequential auto-recognized handwriting lines stay neatly aligned horizontally and vertically.
/// </summary>
public static class HandwritingRowAligner
{
    public static void SnapTypedBlockToExistingRows(
        IReadOnlyList<TextElement> newRows,
        IReadOnlyList<BoardElement> existingElements,
        double fontSize,
        double lineSpacing = 1.45,
        BoardBackgroundStyle backgroundStyle = BoardBackgroundStyle.LinedPaper)
    {
        if (newRows.Count == 0) return;

        double rowStep = Math.Max(34.0, fontSize * Math.Max(1.1, lineSpacing));
        double anchorX = newRows[0].X;
        double anchorY = newRows[0].Y;

        var existingTexts = existingElements.OfType<TextElement>().ToList();
        if (existingTexts.Count > 0)
        {
            // Case 1: Same horizontal line continuation (to the right of an existing TextElement)
            var sameLineNeighbor = existingTexts
                .Where(t => Math.Abs(t.Y - anchorY) <= Math.Max(22.0, fontSize * 0.85) && anchorX > t.X)
                .OrderBy(t => Math.Abs(t.Y - anchorY))
                .ThenBy(t => anchorX - (t.X + t.Width))
                .FirstOrDefault();

            if (sameLineNeighbor != null && anchorX - (sameLineNeighbor.X + sameLineNeighbor.Width) <= 180.0)
            {
                anchorY = sameLineNeighbor.Y;
                // Ensure zero text overlap when continuing right on the same baseline
                anchorX = Math.Max(anchorX, sameLineNeighbor.X + sameLineNeighbor.Width + 10.0);
            }
            else
            {
                // Case 2: Vertical block continuation below an existing column of typed lines
                var columnAbove = existingTexts
                    .Where(t => Math.Abs(t.X - anchorX) <= 85.0 && anchorY >= t.Y)
                    .OrderByDescending(t => t.Y)
                    .FirstOrDefault();

                if (columnAbove != null && (anchorY - columnAbove.Y) <= rowStep * 4.5)
                {
                    anchorX = columnAbove.X;
                    double refStep = Math.Max(34.0, columnAbove.FontSize * Math.Max(1.1, lineSpacing));
                    int rowDelta = Math.Max(1, (int)Math.Round((anchorY - columnAbove.Y) / refStep));
                    anchorY = columnAbove.Y + rowDelta * refStep;
                    rowStep = refStep;
                }
            }
        }
        else if (backgroundStyle is BoardBackgroundStyle.LinedPaper or BoardBackgroundStyle.PrimaryGrid or BoardBackgroundStyle.SquareGrid)
        {
            // First block on lined/ruled paper: snap top Y cleanly onto 36 px ruled line grid
            const double gridSpacing = 36.0;
            double nearestLine = Math.Round(anchorY / gridSpacing) * gridSpacing;
            if (Math.Abs(nearestLine - anchorY) <= 16.0)
                anchorY = nearestLine + 2.0;
        }

        // Apply exact left alignment & straight constant row intervals across the whole new block
        for (int i = 0; i < newRows.Count; i++)
        {
            newRows[i].X = anchorX;
            newRows[i].Y = anchorY + i * rowStep;
        }
    }
}
