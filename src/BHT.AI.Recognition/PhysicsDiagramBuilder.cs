using System.Windows;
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
    InclinedPlane = 10,
    VariableResistor = 11,
    ClosedSwitch = 12,
    WireHorizontal = 13,
    WireVertical = 14,
    CurrentArrow = 15,
    PlaneMirror = 16,
    LightRay = 17,
    MassBlock = 18,
    Dynamometer = 19,
    Fulcrum = 20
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
                double left = worldX, right = worldX + w, top = worldY, bot = worldY + h;
                double batL = left + w * 0.45, batR = left + w * 0.55;
                double resL = left + w * 0.35, resR = left + w * 0.65;
                double lampCy = top + h * 0.5, lampR = 22 * s;

                // Top wires split at battery gap
                AddLine(list, new(left, top), new(batL, top), colorHex, thickness);
                AddLine(list, new(batR, top), new(right, top), colorHex, thickness);
                // Battery plates (+ long thin red, - short thick dark)
                AddLine(list, new(batL, top - 18 * s), new(batL, top + 18 * s), "#FFDC2626", thickness);
                AddLine(list, new(batR, top - 10 * s), new(batR, top + 10 * s), colorHex, thickness + 2.0);
                // Right wires split by lamp circle
                AddLine(list, new(right, top), new(right, lampCy - lampR), colorHex, thickness);
                AddLine(list, new(right, lampCy + lampR), new(right, bot), colorHex, thickness);
                // Lamp (circle + internal X cross)
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = right - lampR, Y = lampCy - lampR, Width = lampR * 2, Height = lampR * 2, StrokeColorHex = "#FFD97706", FillColorHex = "#FFFEF9C3", StrokeThickness = thickness });
                double d = lampR * 0.707;
                AddLine(list, new(right - d, lampCy - d), new(right + d, lampCy + d), "#FFD97706", thickness);
                AddLine(list, new(right + d, lampCy - d), new(right - d, lampCy + d), "#FFD97706", thickness);
                // Bottom wires split at resistor
                AddLine(list, new(left, bot), new(resL, bot), colorHex, thickness);
                AddLine(list, new(resR, bot), new(right, bot), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = resL, Y = bot - 14 * s, Width = resR - resL, Height = 28 * s, StrokeColorHex = "#FF1D4ED8", FillColorHex = "#FFDBEAFE", StrokeThickness = thickness });
                // Left wire
                AddLine(list, new(left, top), new(left, bot), colorHex, thickness);

                list.Add(new TextElement { X = resL, Y = bot - 14 * s, Width = resR - resL, Height = 28 * s, Text = "R", FontSize = Math.Max(14, 15 * s), ColorHex = "#FF1D4ED8", IsBold = true, Alignment = "Center" });
                list.Add(new TextElement { X = batL - 12 * s, Y = top - 42 * s, Width = 24 * s, Height = 22 * s, Text = "+", FontSize = 15, ColorHex = "#FFDC2626", IsBold = true, Alignment = "Center" });
                list.Add(new TextElement { X = batR - 12 * s, Y = top - 42 * s, Width = 24 * s, Height = 22 * s, Text = "−", FontSize = 15, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;
            }

            case PhysicsSymbolKind.Battery:
                AddLine(list, new(worldX, worldY + 25 * s), new(worldX + 50 * s, worldY + 25 * s), colorHex, thickness);
                AddLine(list, new(worldX + 50 * s, worldY), new(worldX + 50 * s, worldY + 50 * s), "#FFDC2626", thickness);
                AddLine(list, new(worldX + 66 * s, worldY + 12 * s), new(worldX + 66 * s, worldY + 38 * s), colorHex, thickness + 2.0);
                AddLine(list, new(worldX + 66 * s, worldY + 25 * s), new(worldX + 116 * s, worldY + 25 * s), colorHex, thickness);
                list.Add(new TextElement { X = worldX + 38 * s, Y = worldY - 26, Width = 24 * s, Height = 24, Text = "+", FontSize = 16, ColorHex = "#FFDC2626", IsBold = true, Alignment = "Center" });
                list.Add(new TextElement { X = worldX + 54 * s, Y = worldY - 26, Width = 24 * s, Height = 24, Text = "−", FontSize = 16, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;

            case PhysicsSymbolKind.Resistor:
                AddLine(list, new(worldX, worldY + 16 * s), new(worldX + 35 * s, worldY + 16 * s), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX + 35 * s, Y = worldY, Width = 80 * s, Height = 32 * s, StrokeColorHex = colorHex, FillColorHex = "#FFDBEAFE", StrokeThickness = thickness });
                AddLine(list, new(worldX + 115 * s, worldY + 16 * s), new(worldX + 150 * s, worldY + 16 * s), colorHex, thickness);
                list.Add(new TextElement { X = worldX + 35 * s, Y = worldY + 34 * s, Width = 80 * s, Height = 28, Text = "R", FontSize = 18, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;

            case PhysicsSymbolKind.Lamp:
            {
                double r = 26 * s;
                double cx = worldX + 32 * s + r, cy = worldY + r;
                AddLine(list, new(worldX, cy), new(worldX + 32 * s, cy), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = cx - r, Y = cy - r, Width = r * 2, Height = r * 2, StrokeColorHex = colorHex, FillColorHex = "#FFFEF9C3", StrokeThickness = thickness });
                double d = r * 0.707;
                AddLine(list, new(cx - d, cy - d), new(cx + d, cy + d), colorHex, thickness);
                AddLine(list, new(cx + d, cy - d), new(cx - d, cy + d), colorHex, thickness);
                AddLine(list, new(cx + r, cy), new(cx + r + 32 * s, cy), colorHex, thickness);
                break;
            }

            case PhysicsSymbolKind.Ammeter:
            case PhysicsSymbolKind.Voltmeter:
            {
                string sym = kind == PhysicsSymbolKind.Ammeter ? "A" : "V";
                double r = 26 * s;
                double cx = worldX + 32 * s + r, cy = worldY + r;
                AddLine(list, new(worldX, cy), new(cx - r, cy), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = cx - r, Y = cy - r, Width = r * 2, Height = r * 2, StrokeColorHex = colorHex, FillColorHex = "#FFFFFFFF", StrokeThickness = thickness });
                AddLine(list, new(cx + r, cy), new(cx + r + 32 * s, cy), colorHex, thickness);
                // Exact concentric TextElement box so "A" or "V" renders DEAD CENTER inside the circle
                list.Add(new TextElement
                {
                    X = cx - r,
                    Y = cy - r,
                    Width = r * 2,
                    Height = r * 2,
                    Text = sym,
                    FontSize = Math.Max(15, 22 * s),
                    ColorHex = colorHex,
                    IsBold = true,
                    Alignment = "Center"
                });
                break;
            }

            case PhysicsSymbolKind.Switch:
            {
                double dotR = 3.5 * s;
                double cy = worldY + 26 * s;
                AddLine(list, new(worldX, cy), new(worldX + 40 * s, cy), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = worldX + 40 * s - dotR, Y = cy - dotR, Width = dotR * 2, Height = dotR * 2, StrokeColorHex = colorHex, FillColorHex = colorHex, StrokeThickness = 1.5 });
                AddLine(list, new(worldX + 40 * s, cy), new(worldX + 86 * s, worldY + 2 * s), "#FFDC2626", thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = worldX + 90 * s - dotR, Y = cy - dotR, Width = dotR * 2, Height = dotR * 2, StrokeColorHex = colorHex, FillColorHex = colorHex, StrokeThickness = 1.5 });
                AddLine(list, new(worldX + 90 * s, cy), new(worldX + 130 * s, cy), colorHex, thickness);
                list.Add(new TextElement { X = worldX + 40 * s, Y = cy + 6, Width = 50 * s, Height = 26, Text = "K", FontSize = 17, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;
            }

            case PhysicsSymbolKind.ConvergingLens:
            case PhysicsSymbolKind.DivergingLens:
            {
                bool conv = kind == PhysicsSymbolKind.ConvergingLens;
                double w = 320 * s, h = 180 * s;
                double cx = worldX + w * 0.5;
                double topY = worldY + 14 * s;
                double botY = worldY + h - 14 * s;
                double midY = worldY + h * 0.5;
                string lensColor = "#FF0284C7";
                double lw = thickness + 0.6;

                // Optical axis (Δ)
                list.Add(new ShapeElement { ShapeKind = ShapeKind.DashedLine, IsDashed = true, X = worldX, Y = midY, Width = w, Height = 2, ControlPoints = { new(worldX, midY), new(worldX + w, midY) }, StrokeColorHex = "#FF64748B", StrokeThickness = 1.8 });

                if (conv)
                {
                    // Converging lens: vertical body with outward arrowheads ↑ (top) and ↓ (bottom)
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = cx, Y = topY, Width = 2, Height = botY - topY, ControlPoints = { new(cx, botY), new(cx, topY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                    list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = cx, Y = topY, Width = 2, Height = botY - topY, ControlPoints = { new(cx, topY), new(cx, botY) }, StrokeColorHex = lensColor, StrokeThickness = lw });
                }
                else
                {
                    // Diverging lens (scientifically exact biconcave cross-section, ZERO arrowheads):
                    // thick flat rims at top & bottom, inward concave curves ) ( on left and right, dashed center plane
                    double halfW = 16 * s;
                    AddLine(list, new(cx - halfW, topY), new(cx + halfW, topY), lensColor, lw);
                    AddLine(list, new(cx - halfW, botY), new(cx + halfW, botY), lensColor, lw);
                    list.Add(new ShapeElement
                    {
                        ShapeKind = ShapeKind.Curve,
                        X = cx - halfW,
                        Y = topY,
                        Width = halfW,
                        Height = botY - topY,
                        ControlPoints = { new(cx - halfW, topY), new(cx - 2 * s, midY), new(cx - halfW, botY) },
                        StrokeColorHex = lensColor,
                        StrokeThickness = lw
                    });
                    list.Add(new ShapeElement
                    {
                        ShapeKind = ShapeKind.Curve,
                        X = cx,
                        Y = topY,
                        Width = halfW,
                        Height = botY - topY,
                        ControlPoints = { new(cx + halfW, topY), new(cx + 2 * s, midY), new(cx + halfW, botY) },
                        StrokeColorHex = lensColor,
                        StrokeThickness = lw
                    });
                    list.Add(new ShapeElement
                    {
                        ShapeKind = ShapeKind.DashedLine,
                        IsDashed = true,
                        X = cx,
                        Y = topY,
                        Width = 2,
                        Height = botY - topY,
                        ControlPoints = { new(cx, topY), new(cx, botY) },
                        StrokeColorHex = lensColor,
                        StrokeThickness = 1.6
                    });
                }

                list.Add(new TextElement { X = cx - 90, Y = worldY + h + 6, Width = 180, Height = 30, Text = conv ? "Thấu kính hội tụ" : "Thấu kính phân kỳ", FontSize = 15, ColorHex = lensColor, IsBold = true, Alignment = "Center" });
                list.Add(new TextElement { X = cx - 26 * s, Y = midY + 4, Width = 24, Height = 24, Text = "O", FontSize = 14, ColorHex = colorHex, IsBold = true });
                list.Add(new TextElement { X = cx - 95 * s, Y = midY + 6, Width = 36, Height = 26, Text = "F", FontSize = 15, ColorHex = colorHex, IsBold = true });
                list.Add(new TextElement { X = cx + 80 * s, Y = midY + 6, Width = 36, Height = 26, Text = "F'", FontSize = 15, ColorHex = colorHex, IsBold = true });
                break;
            }

            case PhysicsSymbolKind.ForceVector:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX, Y = worldY + 12 * s, Width = 64 * s, Height = 44 * s, StrokeColorHex = colorHex, FillColorHex = "#FFE2E8F0", StrokeThickness = thickness });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = worldX + 64 * s, Y = worldY + 34 * s, Width = 120 * s, Height = 2, ControlPoints = { new(worldX + 64 * s, worldY + 34 * s), new(worldX + 184 * s, worldY + 34 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness + 1 });
                list.Add(new TextElement { X = worldX + 115 * s, Y = worldY + 4 * s, Width = 60, Height = 28, Text = "F⃗", FontSize = 20, ColorHex = "#FFDC2626", IsBold = true });
                break;

            case PhysicsSymbolKind.InclinedPlane:
            {
                // Scientifically accurate right-angled inclined ramp + block m + vertical P and perpendicular N
                double w = 260 * s, h = 140 * s;
                var topV = new Point(worldX, worldY);
                var corner = new Point(worldX, worldY + h);
                var rightV = new Point(worldX + w, worldY + h);
                AddLine(list, topV, corner, colorHex, thickness);
                AddLine(list, corner, rightV, colorHex, thickness);
                AddLine(list, topV, rightV, colorHex, thickness);
                // Right-angle mark at bottom-left corner
                AddLine(list, new(corner.X, corner.Y - 14 * s), new(corner.X + 14 * s, corner.Y - 14 * s), colorHex, 1.8);
                AddLine(list, new(corner.X + 14 * s, corner.Y - 14 * s), new(corner.X + 14 * s, corner.Y), colorHex, 1.8);

                // Block resting on midpoint of slope
                double midX = worldX + w * 0.48;
                double midY = worldY + h * 0.48;
                double angleDeg = Math.Atan2(h, w) * 180.0 / Math.PI;
                list.Add(new ShapeElement
                {
                    ShapeKind = ShapeKind.Rectangle,
                    X = midX - 24 * s,
                    Y = midY - 36 * s,
                    Width = 48 * s,
                    Height = 32 * s,
                    RotationDegrees = angleDeg,
                    StrokeColorHex = "#FF1D4ED8",
                    FillColorHex = "#FFDBEAFE",
                    StrokeThickness = thickness
                });
                // Gravity P straight down from block center
                var com = new Point(midX + 4 * s, midY - 22 * s);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = com.X, Y = com.Y, Width = 2, Height = 80 * s, ControlPoints = { new(com.X, com.Y), new(com.X, com.Y + 80 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                list.Add(new TextElement { X = com.X + 8, Y = com.Y + 48 * s, Width = 36, Height = 28, Text = "P⃗", FontSize = 18, ColorHex = "#FFDC2626", IsBold = true });
                break;
            }

            case PhysicsSymbolKind.VariableResistor:
                AddLine(list, new(worldX, worldY + 26 * s), new(worldX + 32 * s, worldY + 26 * s), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX + 32 * s, Y = worldY + 10 * s, Width = 80 * s, Height = 32 * s, StrokeColorHex = colorHex, FillColorHex = "#FFDBEAFE", StrokeThickness = thickness });
                AddLine(list, new(worldX + 112 * s, worldY + 26 * s), new(worldX + 144 * s, worldY + 26 * s), colorHex, thickness);
                // Slider arrow onto resistor body
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = worldX + 72 * s, Y = worldY - 18 * s, Width = 2, Height = 28 * s, ControlPoints = { new(worldX + 72 * s, worldY - 18 * s), new(worldX + 72 * s, worldY + 10 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 32 * s, Y = worldY + 44 * s, Width = 80 * s, Height = 26, Text = "Rb", FontSize = 16, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;

            case PhysicsSymbolKind.ClosedSwitch:
            {
                double dotR = 3.5 * s, cy = worldY + 20 * s;
                AddLine(list, new(worldX, cy), new(worldX + 120 * s, cy), colorHex, thickness);
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = worldX + 36 * s - dotR, Y = cy - dotR, Width = dotR * 2, Height = dotR * 2, StrokeColorHex = colorHex, FillColorHex = colorHex, StrokeThickness = 1.5 });
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = worldX + 84 * s - dotR, Y = cy - dotR, Width = dotR * 2, Height = dotR * 2, StrokeColorHex = colorHex, FillColorHex = colorHex, StrokeThickness = 1.5 });
                list.Add(new TextElement { X = worldX + 36 * s, Y = cy + 6, Width = 48 * s, Height = 26, Text = "K", FontSize = 16, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;
            }

            case PhysicsSymbolKind.WireHorizontal:
                AddLine(list, new(worldX, worldY), new(worldX + 110 * s, worldY), colorHex, thickness);
                break;

            case PhysicsSymbolKind.WireVertical:
                AddLine(list, new(worldX, worldY), new(worldX, worldY + 110 * s), colorHex, thickness);
                break;

            case PhysicsSymbolKind.CurrentArrow:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = worldX, Y = worldY + 10 * s, Width = 90 * s, Height = 2, ControlPoints = { new(worldX, worldY + 10 * s), new(worldX + 90 * s, worldY + 10 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 32 * s, Y = worldY - 18, Width = 28, Height = 24, Text = "I", FontSize = 16, ColorHex = "#FFDC2626", IsBold = true, Alignment = "Center" });
                break;

            case PhysicsSymbolKind.PlaneMirror:
            {
                double len = 160 * s;
                AddLine(list, new(worldX, worldY), new(worldX + len, worldY), colorHex, thickness + 0.6);
                for (double hx = 10 * s; hx <= len - 6 * s; hx += 14 * s)
                    AddLine(list, new(worldX + hx, worldY), new(worldX + hx - 8 * s, worldY + 10 * s), "#FF64748B", 1.6);
                break;
            }

            case PhysicsSymbolKind.LightRay:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = worldX, Y = worldY, Width = 140 * s, Height = 60 * s, ControlPoints = { new(worldX, worldY), new(worldX + 140 * s, worldY + 60 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = thickness });
                break;

            case PhysicsSymbolKind.MassBlock:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX, Y = worldY, Width = 64 * s, Height = 44 * s, StrokeColorHex = colorHex, FillColorHex = "#FFDBEAFE", StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX, Y = worldY, Width = 64 * s, Height = 44 * s, Text = "m", FontSize = 18, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;

            case PhysicsSymbolKind.Dynamometer:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX + 12 * s, Y = worldY, Width = 32 * s, Height = 100 * s, StrokeColorHex = colorHex, FillColorHex = "#FFF8FAFC", StrokeThickness = thickness });
                AddLine(list, new(worldX + 28 * s, worldY + 12 * s), new(worldX + 28 * s, worldY + 68 * s), "#FFDC2626", thickness);
                AddLine(list, new(worldX + 28 * s, worldY + 100 * s), new(worldX + 28 * s, worldY + 128 * s), colorHex, thickness);
                list.Add(new TextElement { X = worldX, Y = worldY + 130 * s, Width = 56 * s, Height = 26, Text = "Lực kế", FontSize = 13, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;

            case PhysicsSymbolKind.Fulcrum:
                list.Add(new ShapeElement { ShapeKind = ShapeKind.Triangle, X = worldX, Y = worldY, Width = 44 * s, Height = 38 * s, StrokeColorHex = colorHex, FillColorHex = "#FFE2E8F0", StrokeThickness = thickness });
                list.Add(new TextElement { X = worldX + 8 * s, Y = worldY + 40 * s, Width = 28 * s, Height = 24, Text = "O", FontSize = 15, ColorHex = colorHex, IsBold = true, Alignment = "Center" });
                break;
        }

        return list;
    }

    private static void AddLine(List<BoardElement> list, Point p1, Point p2, string color, double thickness)
    {
        list.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.Line,
            X = Math.Min(p1.X, p2.X),
            Y = Math.Min(p1.Y, p2.Y),
            Width = Math.Max(2, Math.Abs(p2.X - p1.X)),
            Height = Math.Max(2, Math.Abs(p2.Y - p1.Y)),
            ControlPoints = { new InkPoint(p1.X, p1.Y), new InkPoint(p2.X, p2.Y) },
            StrokeColorHex = color,
            StrokeThickness = thickness
        });
    }
}
