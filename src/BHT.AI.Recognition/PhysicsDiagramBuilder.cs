using BHT.Core.Models;

namespace BHT.AI.Recognition;

public enum PhysicsSymbolKind
{
    CircuitComplete = 0,
    Battery = 1,
    Resistor = 2,
    Lamp = 3,
    Ammeter = 4,
    Voltmeter = 5,
    Switch = 6,
    ConvergingLens = 7,
    DivergingLens = 8,
    ForceVector = 9,
    InclinedPlane = 10
}

public static class PhysicsDiagramBuilder
{
    public static List<BoardElement> BuildPhysicsSymbol(
        PhysicsSymbolKind kind,
        double worldX,
        double worldY,
        double scale = 1.0,
        string colorHex = "#FF1E293B",
        double thickness = 2.6)
    {
        var list = new List<BoardElement>();
        double s = Math.Clamp(scale, 0.5, 2.5);

        switch (kind)
        {
            case PhysicsSymbolKind.CircuitComplete:
            {
                double w = 320 * s, h = 190 * s;
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX, Y = worldY, Width = w, Height = h, StrokeColorHex = colorHex, StrokeThickness = thickness });
                // Battery on top
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + w * 0.44, Y = worldY - 18 * s, Width = 2, Height = 36 * s, ControlPoints = { new(worldX + w * 0.44, worldY - 18 * s), new(worldX + w * 0.44, worldY + 18 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness + 1 });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + w * 0.52, Y = worldY - 9 * s, Width = 2, Height = 18 * s, ControlPoints = { new(worldX + w * 0.52, worldY - 9 * s), new(worldX + w * 0.52, worldY + 9 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness + 2 });
                // Lamp on right
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = worldX + w - 22 * s, Y = worldY + h * 0.35, Width = 44 * s, Height = 44 * s, StrokeColorHex = "#FFD97706", FillColorHex = "#FFFEF9C3", StrokeThickness = thickness });
                // Resistor on bottom
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX + w * 0.35, Y = worldY + h - 14 * s, Width = w * 0.3, Height = 28 * s, StrokeColorHex = "#FF1D4ED8", FillColorHex = "#FFDBEAFE", StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + w * 0.38, Y = worldY + h + 18 * s, Width = 120, Height = 30, Text = "Điện trở R", FontSize = 15, ColorHex = "#FF1D4ED8", IsBold = true });
                list.Add(new TextElement { X = worldX + w * 0.39, Y = worldY - 46 * s, Width = 110, Height = 28, Text = "+  Nguồn  −", FontSize = 14, ColorHex = "#FFDC2626", IsBold = true });
                break;
            }

            case PhysicsSymbolKind.Battery:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX, Y = worldY + 25 * s, Width = 50 * s, Height = 2, ControlPoints = { new(worldX, worldY + 25 * s), new(worldX + 50 * s, worldY + 25 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 50 * s, Y = worldY, Width = 2, Height = 50 * s, ControlPoints = { new(worldX + 50 * s, worldY), new(worldX + 50 * s, worldY + 50 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 64 * s, Y = worldY + 12 * s, Width = 2, Height = 26 * s, ControlPoints = { new(worldX + 64 * s, worldY + 12 * s), new(worldX + 64 * s, worldY + 38 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness + 1.5 });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 64 * s, Y = worldY + 25 * s, Width = 50 * s, Height = 2, ControlPoints = { new(worldX + 64 * s, worldY + 25 * s), new(worldX + 114 * s, worldY + 25 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 34 * s, Y = worldY - 24, Width = 80, Height = 26, Text = "+    −", FontSize = 16, ColorHex = "#FFDC2626", IsBold = true });
                break;

            case PhysicsSymbolKind.Resistor:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX, Y = worldY + 16 * s, Width = 35 * s, Height = 2, ControlPoints = { new(worldX, worldY + 16 * s), new(worldX + 35 * s, worldY + 16 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX + 35 * s, Y = worldY, Width = 80 * s, Height = 32 * s, StrokeColorHex = colorHex, FillColorHex = "#FFDBEAFE", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 115 * s, Y = worldY + 16 * s, Width = 35 * s, Height = 2, ControlPoints = { new(worldX + 115 * s, worldY + 16 * s), new(worldX + 150 * s, worldY + 16 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 58 * s, Y = worldY + 34 * s, Width = 60, Height = 28, Text = "R", FontSize = 18, ColorHex = colorHex, IsBold = true });
                break;

            case PhysicsSymbolKind.Lamp:
            case PhysicsSymbolKind.Ammeter:
            case PhysicsSymbolKind.Voltmeter:
            {
                string sym = kind == PhysicsSymbolKind.Lamp ? "✕" : (kind == PhysicsSymbolKind.Ammeter ? "A" : "V");
                double r = 26 * s;
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX, Y = worldY + r, Width = 32 * s, Height = 2, ControlPoints = { new(worldX, worldY + r), new(worldX + 32 * s, worldY + r) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = worldX + 32 * s, Y = worldY, Width = r * 2, Height = r * 2, StrokeColorHex = colorHex, FillColorHex = "#FFFFFFFF", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 32 * s + r * 2, Y = worldY + r, Width = 32 * s, Height = 2, ControlPoints = { new(worldX + 32 * s + r * 2, worldY + r), new(worldX + 64 * s + r * 2, worldY + r) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 32 * s + r - 12, Y = worldY + r - 15, Width = 32, Height = 30, Text = sym, FontSize = 20, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;
            }

            case PhysicsSymbolKind.Switch:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX, Y = worldY + 26 * s, Width = 40 * s, Height = 2, ControlPoints = { new(worldX, worldY + 26 * s), new(worldX + 40 * s, worldY + 26 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 40 * s, Y = worldY, Width = 50 * s, Height = 26 * s, ControlPoints = { new(worldX + 40 * s, worldY + 26 * s), new(worldX + 86 * s, worldY + 2 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX + 90 * s, Y = worldY + 26 * s, Width = 40 * s, Height = 2, ControlPoints = { new(worldX + 90 * s, worldY + 26 * s), new(worldX + 130 * s, worldY + 26 * s) }, StrokeColorHex = colorHex, StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 52 * s, Y = worldY + 32 * s, Width = 50, Height = 26, Text = "K", FontSize = 17, ColorHex = colorHex, IsBold = true });
                break;

            case PhysicsSymbolKind.ConvergingLens:
            case PhysicsSymbolKind.DivergingLens:
            {
                bool conv = kind == PhysicsSymbolKind.ConvergingLens;
                double w = 320 * s, h = 180 * s;
                double cx = worldX + w * 0.5;
                double topY = worldY + 14 * s;
                double botY = worldY + h - 14 * s;
                string lensColor = "#FF0284C7";
                double lw = thickness + 0.6;

                // Optical axis (Δ)
                list.Add(new ShapeElement { ShapeKind = ShapeKind.DashedLine, X = worldX, Y = worldY + h * 0.5, Width = w, Height = 2, ControlPoints = { new(worldX, worldY + h * 0.5), new(worldX + w, worldY + h * 0.5) }, StrokeColorHex = "#FF64748B", StrokeThickness = 1.8 });

                if (conv)
                {
                    // Converging lens: vertical body with outward arrowheads ↑ (top) and ↓ (bottom)
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = cx, Y = topY, Width = 2, Height = botY - topY, ControlPoints = { new(cx, botY), new(cx, topY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = cx, Y = topY, Width = 2, Height = botY - topY, ControlPoints = { new(cx, topY), new(cx, botY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                }
                else
                {
                    // Diverging lens (SGK Vật lý): vertical body with inverted V-wings flaring outward at top (╲╱) and bottom (╱╲)
                    double wingX = 14 * s, wingY = 12 * s;
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = cx, Y = topY, Width = 2, Height = botY - topY, ControlPoints = { new(cx, topY), new(cx, botY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                    // Top inward V (tips at topY - wingY, vertex at topY)
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = cx - wingX, Y = topY - wingY, Width = wingX, Height = wingY, ControlPoints = { new(cx - wingX, topY - wingY), new(cx, topY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = cx, Y = topY - wingY, Width = wingX, Height = wingY, ControlPoints = { new(cx + wingX, topY - wingY), new(cx, topY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                    // Bottom inward inverted-V (vertex at botY, tips at botY + wingY)
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = cx - wingX, Y = botY, Width = wingX, Height = wingY, ControlPoints = { new(cx, botY), new(cx - wingX, botY + wingY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = cx, Y = botY, Width = wingX, Height = wingY, ControlPoints = { new(cx, botY), new(cx + wingX, botY + wingY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                }

                list.Add(new TextElement { X = cx - 85, Y = worldY + h + 6, Width = 180, Height = 30, Text = conv ? "Thấu kính hội tụ" : "Thấu kính phân kỳ", FontSize = 15, ColorHex = lensColor, IsBold = true, Alignment = "Center" });
                list.Add(new TextElement { X = cx - 95 * s, Y = worldY + h * 0.5 + 8, Width = 36, Height = 26, Text = "F", FontSize = 15, ColorHex = colorHex, IsBold = true });
                list.Add(new TextElement { X = cx + 80 * s, Y = worldY + h * 0.5 + 8, Width = 36, Height = 26, Text = "F'", FontSize = 15, ColorHex = colorHex, IsBold = true });
                break;
            }

            case PhysicsSymbolKind.ForceVector:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX, Y = worldY + 12 * s, Width = 64 * s, Height = 44 * s, StrokeColorHex = colorHex, FillColorHex = "#FFE2E8F0", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = worldX + 64 * s, Y = worldY + 34 * s, Width = 120 * s, Height = 2, ControlPoints = { new(worldX + 64 * s, worldY + 34 * s), new(worldX + 184 * s, worldY + 34 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness + 1 });
                list.Add(new TextElement { X = worldX + 115 * s, Y = worldY + 4 * s, Width = 60, Height = 28, Text = "F⃗", FontSize = 20, ColorHex = "#FFDC2626", IsBold = true });
                break;

            case PhysicsSymbolKind.InclinedPlane:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Triangle, X = worldX, Y = worldY, Width = 240 * s, Height = 130 * s, StrokeColorHex = colorHex, FillColorHex = "#2264748B", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = worldX + 120 * s, Y = worldY + 60 * s, Width = 2, Height = 85 * s, ControlPoints = { new(worldX + 120 * s, worldY + 60 * s), new(worldX + 120 * s, worldY + 145 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 126 * s, Y = worldY + 100 * s, Width = 40, Height = 28, Text = "P⃗", FontSize = 18, ColorHex = "#FFDC2626", IsBold = true });
                break;
        }

        return list;
    }
}
