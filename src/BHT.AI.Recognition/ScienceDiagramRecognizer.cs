using BHT.Core.Models;

namespace BHT.AI.Recognition;

public sealed record ScienceDiagramResult(
    string DiagramType,
    string Description,
    List<BoardElement> GeneratedElements);

public static class ScienceDiagramRecognizer
{
    public static ScienceDiagramResult RecognizeScienceSketch(IReadOnlyList<StrokeData> strokes)
    {
        if (strokes.Count == 0)
            return new ScienceDiagramResult("Không xác định", "Chưa có nét vẽ để nhận diện.", new List<BoardElement>());

        WorldRect union = WorldRect.Empty;
        foreach (var s in strokes) union = WorldRect.Union(union, s.Bounds);

        bool hasAxesCross = strokes.Count >= 2 && DetectOrthogonalCross(strokes);
        bool hasCircularOrLoop = strokes.Any(s =>
        {
            var res = HandDrawnShapeRecognizer.RecognizeFromStrokes(new[] { s });
            return res?.Shape.ShapeKind is ShapeKind.Circle or ShapeKind.Ellipse;
        });
        bool hasZigZag = strokes.Any(IsZigZagResistorStroke);

        // 1. Physics Electric Circuit (Mạch điện THCS)
        if (hasZigZag || (strokes.Count >= 3 && hasCircularOrLoop && !hasAxesCross))
        {
            var generated = BuildCleanCircuitDiagram(union.X, union.Y, Math.Max(260, union.Width), Math.Max(160, union.Height));
            return new ScienceDiagramResult(
                "Sơ đồ Mạch điện Vật lý",
                "Nhận diện mạch điện gồm Nguồn điện (Pin), Điện trở R / Bóng đèn và Dây dẫn nối kín.",
                generated);
        }

        // 2. Coordinate System / Physics Graph (Hệ trục tọa độ)
        if (hasAxesCross)
        {
            var axis = new ShapeElement
            {
                ShapeKind = ShapeKind.CoordinateAxis,
                X = union.X,
                Y = union.Y,
                Width = Math.Max(280, union.Width),
                Height = Math.Max(220, union.Height),
                StrokeColorHex = "#FF1E40AF",
                StrokeThickness = 2.5
            };
            return new ScienceDiagramResult(
                "Hệ trục tọa độ Oxy / Đồ thị",
                "Chuyển nét phác thảo thành hệ trục tọa độ Oxy chuẩn có chia vạch.",
                new List<BoardElement> { axis });
        }

        // 3. Chemistry Beaker / Lab Flask (Cốc thí nghiệm Hóa học)
        var beakerElements = BuildBeakerDiagram(union.X, union.Y, Math.Max(140, union.Width), Math.Max(170, union.Height));
        return new ScienceDiagramResult(
            "Dụng cụ thí nghiệm Hóa học (Cốc thủy tinh)",
            "Chuẩn hóa nét vẽ thành mô hình cốc thí nghiệm kèm mực dung dịch.",
            beakerElements);
    }

    private static bool DetectOrthogonalCross(IReadOnlyList<StrokeData> strokes)
    {
        bool hasHoriz = false, hasVert = false;
        foreach (var s in strokes)
        {
            var b = s.Bounds;
            if (b.Width > 60 && b.Height < b.Width * 0.25) hasHoriz = true;
            if (b.Height > 60 && b.Width < b.Height * 0.25) hasVert = true;
        }
        return hasHoriz && hasVert;
    }

    private static bool IsZigZagResistorStroke(StrokeData s)
    {
        if (s.Points.Count < 8) return false;
        int reversals = 0;
        for (int i = 2; i < s.Points.Count; i++)
        {
            double dy1 = s.Points[i - 1].Y - s.Points[i - 2].Y;
            double dy2 = s.Points[i].Y - s.Points[i - 1].Y;
            if ((dy1 > 1.5 && dy2 < -1.5) || (dy1 < -1.5 && dy2 > 1.5))
                reversals++;
        }
        return reversals >= 4;
    }

    private static List<BoardElement> BuildCleanCircuitDiagram(double x, double y, double w, double h)
    {
        var list = new List<BoardElement>
        {
            // Outer circuit loop
            new ShapeElement
            {
                ShapeKind = ShapeKind.Rectangle,
                X = x, Y = y, Width = w, Height = h,
                StrokeColorHex = "#FF1E293B", StrokeThickness = 2.5
            },
            // Lamp / Ammeter circle on right branch
            new ShapeElement
            {
                ShapeKind = ShapeKind.Circle,
                X = x + w * 0.72, Y = y - 22, Width = 44, Height = 44,
                StrokeColorHex = "#FFDC2626", FillColorHex = "#FFFEF9C3", StrokeThickness = 2.5
            },
            // Resistor block on bottom branch
            new ShapeElement
            {
                ShapeKind = ShapeKind.Rectangle,
                X = x + w * 0.35, Y = y + h - 14, Width = w * 0.30, Height = 28,
                StrokeColorHex = "#FF1D4ED8", FillColorHex = "#FFDBEAFE", StrokeThickness = 2.5
            },
            new TextElement
            {
                X = x + w * 0.38, Y = y + h + 18, Width = 120, Height = 32,
                Text = "R (Điện trở)", FontSize = 16, ColorHex = "#FF1D4ED8", IsBold = true
            },
            new TextElement
            {
                X = x + w * 0.72 - 10, Y = y - 52, Width = 120, Height = 32,
                Text = "Đèn / (A)", FontSize = 16, ColorHex = "#FFDC2626", IsBold = true
            }
        };
        return list;
    }

    private static List<BoardElement> BuildBeakerDiagram(double x, double y, double w, double h)
    {
        return new List<BoardElement>
        {
            new ShapeElement
            {
                ShapeKind = ShapeKind.Rectangle,
                X = x, Y = y, Width = w, Height = h,
                StrokeColorHex = "#FF0F172A", StrokeThickness = 2.8
            },
            new ShapeElement
            {
                ShapeKind = ShapeKind.Rectangle,
                X = x + 4, Y = y + h * 0.45, Width = w - 8, Height = h * 0.55 - 4,
                StrokeColorHex = "#FF0284C7", FillColorHex = "#6638BDF8", StrokeThickness = 1.5
            },
            new TextElement
            {
                X = x, Y = y + h + 8, Width = Math.Max(140, w), Height = 34,
                Text = "Dung dịch thí nghiệm", FontSize = 15, ColorHex = "#FF0369A1", Alignment = "Center"
            }
        };
    }
}
