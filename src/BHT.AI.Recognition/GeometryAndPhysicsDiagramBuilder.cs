using System.Windows;
using BHT.Core.Models;

namespace BHT.AI.Recognition;

public enum DiagramKind
{
    // 3D Solid Geometry (Hình học không gian)
    PyramidSquareRegular,
    PyramidSquarePerpEdge,
    PyramidTriangleRegular,
    Cuboid,
    TriangularPrism,
    Cone,
    Cylinder,
    Sphere,

    // 2D Plane Geometry (Hình học phẳng)
    RightTriangleAltitude,
    IsoscelesTriangle,
    Trapezoid,
    Parallelogram,
    Rhombus,
    CircleWithTangents,
    CircleWithChord,

    // Extended Physics (Vật lý)
    Lever,
    Pulley,
    SeriesCircuit,
    ParallelCircuit,
    LightReflection,
    LightRefraction,
    LensObjectImage,
    CommunicatingVessels
}

/// <summary>
/// Builds mathematically structured 3D solid geometry, 2D plane geometry,
/// and Physics diagrams composed of editable ShapeElements and TextElements.
/// </summary>
public static class GeometryAndPhysicsDiagramBuilder
{
    public static List<BoardElement> Build(
        DiagramKind kind,
        double worldX,
        double worldY,
        double scale = 1.0,
        string strokeColorHex = "#FF1E293B",
        double thickness = 2.6)
    {
        var list = new List<BoardElement>();
        double s = Math.Clamp(scale, 0.5, 2.2);

        switch (kind)
        {
            case DiagramKind.PyramidSquareRegular:
                list.Add(CreateSolid3D(Solid3DKind.PyramidSquareRegular, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.PyramidSquarePerpEdge:
                list.Add(CreateSolid3D(Solid3DKind.PyramidSquarePerpSA, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.PyramidTriangleRegular:
                list.Add(CreateSolid3D(Solid3DKind.PyramidTriangleRegular, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.Cuboid:
                list.Add(CreateSolid3D(Solid3DKind.Cuboid, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.TriangularPrism:
                list.Add(CreateSolid3D(Solid3DKind.TriangularPrism, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.Cone:
                list.Add(CreateSolid3D(Solid3DKind.Cone, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.Cylinder:
                list.Add(CreateSolid3D(Solid3DKind.Cylinder, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.Sphere:
                list.Add(CreateSolid3D(Solid3DKind.Sphere, worldX, worldY, s, strokeColorHex, thickness));
                break;
            case DiagramKind.RightTriangleAltitude:
                BuildRightTriangle(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.IsoscelesTriangle:
                BuildIsoscelesTriangle(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.Trapezoid:
                BuildTrapezoid(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.Parallelogram:
                BuildParallelogram(list, worldX, worldY, s, strokeColorHex, thickness, isRhombus: false);
                break;
            case DiagramKind.Rhombus:
                BuildParallelogram(list, worldX, worldY, s, strokeColorHex, thickness, isRhombus: true);
                break;
            case DiagramKind.CircleWithTangents:
                BuildCircleWithTangents(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.CircleWithChord:
                BuildCircleWithChord(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.Lever:
                BuildLever(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.Pulley:
                BuildPulley(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.SeriesCircuit:
                BuildCircuit(list, worldX, worldY, s, strokeColorHex, thickness, parallel: false);
                break;
            case DiagramKind.ParallelCircuit:
                BuildCircuit(list, worldX, worldY, s, strokeColorHex, thickness, parallel: true);
                break;
            case DiagramKind.LightReflection:
                BuildOpticsInterface(list, worldX, worldY, s, strokeColorHex, thickness, isRefraction: false);
                break;
            case DiagramKind.LightRefraction:
                BuildOpticsInterface(list, worldX, worldY, s, strokeColorHex, thickness, isRefraction: true);
                break;
            case DiagramKind.LensObjectImage:
                BuildLensObjectImage(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
            case DiagramKind.CommunicatingVessels:
                BuildCommunicatingVessels(list, worldX, worldY, s, strokeColorHex, thickness);
                break;
        }

        return list;
    }

    #region 2D Plane Geometry

    private static void BuildRightTriangle(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        // Classic ΔABC vuông tại A with đường cao AH (A top-ish or standard bottom-left right angle)
        var A = new Point(x + 110 * s, y + 45 * s);
        var B = new Point(x + 30 * s, y + 205 * s);
        var C = new Point(x + 320 * s, y + 205 * s);

        // Foot H of perpendicular from A to BC (BC is horizontal here -> H = (A.X, B.Y))
        // Note: choose coordinates so AB ⊥ AC! Let's ensure ∠BAC = 90° strictly:
        // If B=(30, 205), C=(320, 205), diameter BC = 290, center M=(175, 205), radius=145.
        // Pick A at angle -125 deg on Thales circle so ∠BAC = 90° exact!
        double cx = x + 175 * s, cy = y + 205 * s, rad = 145 * s;
        B = new Point(cx - rad, cy);
        C = new Point(cx + rad, cy);
        double ang = -2.25; // ~ -129 deg
        A = new Point(cx + rad * Math.Cos(ang), cy + rad * Math.Sin(ang));
        var H = new Point(A.X, cy);

        AddLine(list, A, B, color, t);
        AddLine(list, A, C, color, t);
        AddLine(list, B, C, color, t);
        AddLine(list, A, H, "#FFDC2626", t, dashed: true);
        AddRightAngleMark(list, A, B, C, 14 * s, color);
        AddRightAngleMark(list, H, A, C, 11 * s, "#FFDC2626");

        AddLabel(list, "A", A.X - 6, A.Y - 26, 16, color);
        AddLabel(list, "B", B.X - 20, B.Y + 4, 16, color);
        AddLabel(list, "C", C.X + 8, C.Y + 4, 16, color);
        AddLabel(list, "H", H.X - 6, H.Y + 8, 15, "#FFDC2626");
    }

    private static void BuildIsoscelesTriangle(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        var A = new Point(x + 150 * s, y + 30 * s);
        var B = new Point(x + 45 * s, y + 245 * s);
        var C = new Point(x + 255 * s, y + 245 * s);
        var H = new Point(A.X, B.Y);

        AddLine(list, A, B, color, t);
        AddLine(list, A, C, color, t);
        AddLine(list, B, C, color, t);
        AddLine(list, A, H, "#FFDC2626", t, dashed: true);
        AddRightAngleMark(list, H, A, C, 12 * s, "#FFDC2626");

        AddLabel(list, "A", A.X - 6, A.Y - 26, 16, color);
        AddLabel(list, "B", B.X - 20, B.Y + 4, 16, color);
        AddLabel(list, "C", C.X + 8, C.Y + 4, 16, color);
        AddLabel(list, "H", H.X - 6, H.Y + 8, 15, "#FFDC2626");
    }

    private static void BuildTrapezoid(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        var A = new Point(x + 85 * s, y + 50 * s);
        var B = new Point(x + 235 * s, y + 50 * s);
        var C = new Point(x + 305 * s, y + 215 * s);
        var D = new Point(x + 25 * s, y + 215 * s);
        var H = new Point(A.X, D.Y);

        AddLine(list, A, B, color, t);
        AddLine(list, B, C, color, t);
        AddLine(list, C, D, color, t);
        AddLine(list, D, A, color, t);
        AddLine(list, A, H, "#FFDC2626", t, dashed: true);
        AddRightAngleMark(list, H, A, C, 12 * s, "#FFDC2626");

        AddLabel(list, "A", A.X - 18, A.Y - 18, 16, color);
        AddLabel(list, "B", B.X + 6, B.Y - 18, 16, color);
        AddLabel(list, "C", C.X + 8, C.Y + 2, 16, color);
        AddLabel(list, "D", D.X - 20, D.Y + 2, 16, color);
        AddLabel(list, "H", H.X - 6, H.Y + 6, 15, "#FFDC2626");
    }

    private static void BuildParallelogram(List<BoardElement> list, double x, double y, double s, string color, double t, bool isRhombus)
    {
        var A = isRhombus ? new Point(x + 170 * s, y + 35 * s) : new Point(x + 95 * s, y + 45 * s);
        var B = isRhombus ? new Point(x + 295 * s, y + 145 * s) : new Point(x + 315 * s, y + 45 * s);
        var C = isRhombus ? new Point(x + 170 * s, y + 255 * s) : new Point(x + 245 * s, y + 205 * s);
        var D = isRhombus ? new Point(x + 45 * s, y + 145 * s) : new Point(x + 25 * s, y + 205 * s);
        var O = new Point((A.X + C.X) * 0.5, (A.Y + C.Y) * 0.5);

        AddLine(list, A, B, color, t);
        AddLine(list, B, C, color, t);
        AddLine(list, C, D, color, t);
        AddLine(list, D, A, color, t);
        AddLine(list, A, C, "#FF64748B", Math.Max(1.6, t * 0.8), dashed: true);
        AddLine(list, B, D, "#FF64748B", Math.Max(1.6, t * 0.8), dashed: true);

        if (isRhombus)
            AddRightAngleMark(list, O, A, B, 12 * s, "#FFDC2626");

        AddLabel(list, "A", A.X - 10, A.Y - 24, 16, color);
        AddLabel(list, "B", B.X + 8, B.Y - 10, 16, color);
        AddLabel(list, "C", C.X + 6, C.Y + 4, 16, color);
        AddLabel(list, "D", D.X - 22, D.Y + 2, 16, color);
        AddLabel(list, "O", O.X + 6, O.Y + 2, 15, "#FFDC2626");
    }

    private static void BuildCircleWithTangents(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        double r = 85 * s;
        var O = new Point(x + 115 * s, y + 125 * s);
        double distOM = 215 * s;
        var M = new Point(O.X + distOM, O.Y);
        double alpha = Math.Acos(r / distOM);
        var A = new Point(O.X + r * Math.Cos(-alpha), O.Y + r * Math.Sin(-alpha));
        var B = new Point(O.X + r * Math.Cos(alpha), O.Y + r * Math.Sin(alpha));

        list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = O.X - r, Y = O.Y - r, Width = r * 2, Height = r * 2, StrokeColorHex = color, StrokeThickness = t });
        AddLine(list, M, A, "#FF1D4ED8", t);
        AddLine(list, M, B, "#FF1D4ED8", t);
        AddLine(list, O, A, "#FF64748B", Math.Max(1.8, t * 0.8), dashed: true);
        AddLine(list, O, B, "#FF64748B", Math.Max(1.8, t * 0.8), dashed: true);
        AddLine(list, O, M, "#FFDC2626", Math.Max(1.8, t * 0.8), dashed: true);
        AddRightAngleMark(list, A, O, M, 11 * s, "#FFDC2626");
        AddRightAngleMark(list, B, O, M, 11 * s, "#FFDC2626");

        AddLabel(list, "O", O.X - 18, O.Y - 8, 16, color);
        AddLabel(list, "M", M.X + 8, M.Y - 10, 16, "#FF1D4ED8");
        AddLabel(list, "A", A.X - 4, A.Y - 24, 16, "#FF1D4ED8");
        AddLabel(list, "B", B.X - 4, B.Y + 6, 16, "#FF1D4ED8");
    }

    private static void BuildCircleWithChord(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        double r = 105 * s;
        var O = new Point(x + 130 * s, y + 130 * s);
        double ang1 = 2.35, ang2 = 0.79;
        var A = new Point(O.X + r * Math.Cos(ang1), O.Y + r * Math.Sin(ang1));
        var B = new Point(O.X + r * Math.Cos(ang2), O.Y + r * Math.Sin(ang2));
        var H = new Point((A.X + B.X) * 0.5, (A.Y + B.Y) * 0.5);

        list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = O.X - r, Y = O.Y - r, Width = r * 2, Height = r * 2, StrokeColorHex = color, StrokeThickness = t });
        AddLine(list, A, B, "#FF1D4ED8", t);
        AddLine(list, O, A, "#FF64748B", Math.Max(1.8, t * 0.8), dashed: true);
        AddLine(list, O, B, "#FF64748B", Math.Max(1.8, t * 0.8), dashed: true);
        AddLine(list, O, H, "#FFDC2626", t, dashed: true);
        AddRightAngleMark(list, H, O, B, 11 * s, "#FFDC2626");

        AddLabel(list, "O", O.X - 8, O.Y - 24, 16, color);
        AddLabel(list, "A", A.X - 20, A.Y + 2, 16, "#FF1D4ED8");
        AddLabel(list, "B", B.X + 8, B.Y + 2, 16, "#FF1D4ED8");
        AddLabel(list, "H", H.X - 6, H.Y + 6, 15, "#FFDC2626");
    }

    /// <summary>
    /// Strict triangle builder for AI: draws ONLY requested vertices, right angle, and optional altitude (never extra clutter).
    /// </summary>
    public static List<BoardElement> BuildStrictTriangle(
        double x, double y, double s, string color, double t,
        string vTop, string vLeft, string vRight,
        bool isRightAtTop = false, bool isRightAtLeft = false, bool isRightAtRight = false,
        bool isIsosceles = false, bool isEquilateral = false,
        bool drawAltitudeFromTop = false, string? altitudeFootLabel = null)
    {
        var list = new List<BoardElement>();
        Point A, B, C;
        if (isRightAtTop)
        {
            double cx = x + 175 * s, cy = y + 205 * s, rad = 145 * s;
            B = new Point(cx - rad, cy);
            C = new Point(cx + rad, cy);
            double ang = -2.25;
            A = new Point(cx + rad * Math.Cos(ang), cy + rad * Math.Sin(ang));
        }
        else if (isRightAtLeft)
        {
            A = new Point(x + 45 * s, y + 40 * s);
            B = new Point(x + 45 * s, y + 215 * s);
            C = new Point(x + 300 * s, y + 215 * s);
        }
        else if (isRightAtRight)
        {
            A = new Point(x + 295 * s, y + 40 * s);
            B = new Point(x + 45 * s, y + 215 * s);
            C = new Point(x + 295 * s, y + 215 * s);
        }
        else if (isEquilateral)
        {
            double side = 220 * s;
            double h = side * Math.Sqrt(3) * 0.5;
            B = new Point(x + 40 * s, y + 40 * s + h);
            C = new Point(B.X + side, B.Y);
            A = new Point(B.X + side * 0.5, y + 40 * s);
        }
        else if (isIsosceles)
        {
            A = new Point(x + 150 * s, y + 35 * s);
            B = new Point(x + 45 * s, y + 235 * s);
            C = new Point(x + 255 * s, y + 235 * s);
        }
        else
        {
            A = new Point(x + 115 * s, y + 40 * s);
            B = new Point(x + 35 * s, y + 225 * s);
            C = new Point(x + 295 * s, y + 225 * s);
        }

        AddLine(list, A, B, color, t);
        AddLine(list, A, C, color, t);
        AddLine(list, B, C, color, t);

        if (isRightAtTop) AddRightAngleMark(list, A, B, C, 14 * s, color);
        if (isRightAtLeft) AddRightAngleMark(list, B, A, C, 14 * s, color);
        if (isRightAtRight) AddRightAngleMark(list, C, A, B, 14 * s, color);

        if (drawAltitudeFromTop && isRightAtTop)
        {
            var H = new Point(A.X, B.Y);
            AddLine(list, A, H, "#FFDC2626", t, dashed: true);
            AddRightAngleMark(list, H, A, C, 11 * s, "#FFDC2626");
            if (!string.IsNullOrWhiteSpace(altitudeFootLabel))
                AddLabel(list, altitudeFootLabel!, H.X - 6, H.Y + 8, 15, "#FFDC2626");
        }
        else if (drawAltitudeFromTop)
        {
            var H = new Point(A.X, B.Y);
            AddLine(list, A, H, "#FFDC2626", t, dashed: true);
            AddRightAngleMark(list, H, A, C, 11 * s, "#FFDC2626");
            if (!string.IsNullOrWhiteSpace(altitudeFootLabel))
                AddLabel(list, altitudeFootLabel!, H.X - 6, H.Y + 8, 15, "#FFDC2626");
        }

        AddLabel(list, vTop, A.X - 6, A.Y - 26, 16, color);
        AddLabel(list, vLeft, B.X - 20, B.Y + 4, 16, color);
        AddLabel(list, vRight, C.X + 8, C.Y + 4, 16, color);
        return list;
    }

    public enum StrictQuadKind { Trapezoid, RightTrapezoid, Parallelogram, Rhombus, Rectangle, Square }

    public static List<BoardElement> BuildStrictQuad(
        double x, double y, double s, string color, double t,
        StrictQuadKind quadKind,
        string v1, string v2, string v3, string v4,
        bool includeDiagonals = false, string? centerLabel = null,
        bool includeAltitude = false, string? altitudeFootLabel = null)
    {
        var list = new List<BoardElement>();
        Point A, B, C, D;
        switch (quadKind)
        {
            case StrictQuadKind.Square:
                A = new Point(x + 40 * s, y + 40 * s);
                B = new Point(x + 240 * s, y + 40 * s);
                C = new Point(x + 240 * s, y + 240 * s);
                D = new Point(x + 40 * s, y + 240 * s);
                break;
            case StrictQuadKind.Rectangle:
                A = new Point(x + 40 * s, y + 45 * s);
                B = new Point(x + 300 * s, y + 45 * s);
                C = new Point(x + 300 * s, y + 205 * s);
                D = new Point(x + 40 * s, y + 205 * s);
                break;
            case StrictQuadKind.Rhombus:
                A = new Point(x + 170 * s, y + 35 * s);
                B = new Point(x + 295 * s, y + 145 * s);
                C = new Point(x + 170 * s, y + 255 * s);
                D = new Point(x + 45 * s, y + 145 * s);
                break;
            case StrictQuadKind.Parallelogram:
                A = new Point(x + 95 * s, y + 45 * s);
                B = new Point(x + 315 * s, y + 45 * s);
                C = new Point(x + 245 * s, y + 205 * s);
                D = new Point(x + 25 * s, y + 205 * s);
                break;
            case StrictQuadKind.RightTrapezoid:
                A = new Point(x + 40 * s, y + 50 * s);
                B = new Point(x + 210 * s, y + 50 * s);
                C = new Point(x + 300 * s, y + 215 * s);
                D = new Point(x + 40 * s, y + 215 * s);
                AddRightAngleMark(list, A, B, D, 12 * s, color);
                AddRightAngleMark(list, D, A, C, 12 * s, color);
                break;
            default: // Trapezoid
                A = new Point(x + 85 * s, y + 50 * s);
                B = new Point(x + 235 * s, y + 50 * s);
                C = new Point(x + 305 * s, y + 215 * s);
                D = new Point(x + 25 * s, y + 215 * s);
                break;
        }

        AddLine(list, A, B, color, t);
        AddLine(list, B, C, color, t);
        AddLine(list, C, D, color, t);
        AddLine(list, D, A, color, t);

        if (includeDiagonals || !string.IsNullOrWhiteSpace(centerLabel))
        {
            AddLine(list, A, C, "#FF64748B", Math.Max(1.4, t * 0.8), dashed: true);
            AddLine(list, B, D, "#FF64748B", Math.Max(1.4, t * 0.8), dashed: true);
            var O = new Point((A.X + C.X) * 0.5, (A.Y + C.Y) * 0.5);
            if (quadKind == StrictQuadKind.Rhombus || quadKind == StrictQuadKind.Square)
                AddRightAngleMark(list, O, A, B, 11 * s, "#FFDC2626");
            if (!string.IsNullOrWhiteSpace(centerLabel))
                AddLabel(list, centerLabel!, O.X + 6, O.Y + 2, 15, "#FFDC2626");
        }

        if (includeAltitude)
        {
            var H = new Point(A.X, D.Y);
            AddLine(list, A, H, "#FFDC2626", t, dashed: true);
            AddRightAngleMark(list, H, A, C, 11 * s, "#FFDC2626");
            if (!string.IsNullOrWhiteSpace(altitudeFootLabel))
                AddLabel(list, altitudeFootLabel!, H.X - 6, H.Y + 6, 15, "#FFDC2626");
        }

        AddLabel(list, v1, A.X - 18, A.Y - 22, 16, color);
        AddLabel(list, v2, B.X + 6, B.Y - 22, 16, color);
        AddLabel(list, v3, C.X + 8, C.Y + 2, 16, color);
        AddLabel(list, v4, D.X - 20, D.Y + 2, 16, color);
        return list;
    }

    public static List<BoardElement> BuildStrictCircle(
        double x, double y, double radiusPx, string color, double t,
        string? centerLabel = "O", bool showRadius = false,
        bool drawTangents = false, string outerPointLabel = "M", string tangA = "A", string tangB = "B",
        bool drawChord = false, string chordA = "A", string chordB = "B")
    {
        var list = new List<BoardElement>();
        double r = Math.Clamp(radiusPx, 35, 280);
        var circle = new ShapeElement
        {
            ShapeKind = ShapeKind.Circle,
            X = x,
            Y = y,
            Width = r * 2,
            Height = r * 2,
            StrokeColorHex = color,
            StrokeThickness = t,
            ShowCenter = !string.IsNullOrWhiteSpace(centerLabel),
            CenterLabel = centerLabel ?? "O",
            ShowRadius = showRadius
        };
        list.Add(circle);

        var O = new Point(x + r, y + r);
        if (drawTangents)
        {
            double distOM = r * 2.4;
            var M = new Point(O.X + distOM, O.Y);
            double alpha = Math.Acos(r / distOM);
            var A = new Point(O.X + r * Math.Cos(-alpha), O.Y + r * Math.Sin(-alpha));
            var B = new Point(O.X + r * Math.Cos(alpha), O.Y + r * Math.Sin(alpha));
            AddLine(list, M, A, "#FF1D4ED8", t);
            AddLine(list, M, B, "#FF1D4ED8", t);
            AddLine(list, O, A, "#FF64748B", Math.Max(1.4, t * 0.8), dashed: true);
            AddLine(list, O, B, "#FF64748B", Math.Max(1.4, t * 0.8), dashed: true);
            AddRightAngleMark(list, A, O, M, 10, "#FFDC2626");
            AddRightAngleMark(list, B, O, M, 10, "#FFDC2626");
            AddLabel(list, outerPointLabel, M.X + 8, M.Y - 10, 16, "#FF1D4ED8");
            AddLabel(list, tangA, A.X - 4, A.Y - 24, 16, "#FF1D4ED8");
            AddLabel(list, tangB, B.X - 4, B.Y + 6, 16, "#FF1D4ED8");
        }
        else if (drawChord)
        {
            double ang1 = 2.35, ang2 = 0.79;
            var A = new Point(O.X + r * Math.Cos(ang1), O.Y + r * Math.Sin(ang1));
            var B = new Point(O.X + r * Math.Cos(ang2), O.Y + r * Math.Sin(ang2));
            AddLine(list, A, B, "#FF1D4ED8", t);
            AddLabel(list, chordA, A.X - 20, A.Y + 2, 16, "#FF1D4ED8");
            AddLabel(list, chordB, B.X + 8, B.Y + 2, 16, "#FF1D4ED8");
        }

        return list;
    }

    #endregion

    #region Extended Physics Diagrams

    private static void BuildLever(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        var pivot = new Point(x + 145 * s, y + 110 * s);
        var leftEnd = new Point(x + 25 * s, y + 110 * s);
        var rightEnd = new Point(x + 315 * s, y + 110 * s);

        // Lever beam + fulcrum triangle
        AddLine(list, leftEnd, rightEnd, color, t + 1.5);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Triangle, X = pivot.X - 22 * s, Y = pivot.Y, Width = 44 * s, Height = 38 * s, StrokeColorHex = color, FillColorHex = "#FFE2E8F0", StrokeThickness = t });

        // Forces F1, F2
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = leftEnd.X + 18 * s, Y = leftEnd.Y, Width = 2, Height = 75 * s, ControlPoints = { new(leftEnd.X + 18 * s, leftEnd.Y), new(leftEnd.X + 18 * s, leftEnd.Y + 75 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = t + 0.6 });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = rightEnd.X - 18 * s, Y = rightEnd.Y, Width = 2, Height = 75 * s, ControlPoints = { new(rightEnd.X - 18 * s, rightEnd.Y), new(rightEnd.X - 18 * s, rightEnd.Y + 75 * s) }, StrokeColorHex = "#FF1D4ED8", StrokeThickness = t + 0.6 });

        AddLabel(list, "O", pivot.X - 6, pivot.Y - 26, 16, color);
        AddLabel(list, "d₁", (leftEnd.X + pivot.X) * 0.5, pivot.Y - 24, 15, "#FFDC2626");
        AddLabel(list, "d₂", (pivot.X + rightEnd.X) * 0.5, pivot.Y - 24, 15, "#FF1D4ED8");
        AddLabel(list, "F₁", leftEnd.X + 26 * s, leftEnd.Y + 45 * s, 16, "#FFDC2626");
        AddLabel(list, "F₂", rightEnd.X - 46 * s, rightEnd.Y + 45 * s, 16, "#FF1D4ED8");
    }

    private static void BuildPulley(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        double r = 34 * s;
        var center = new Point(x + 120 * s, y + 85 * s);
        // Ceiling support
        AddLine(list, new Point(center.X - 50 * s, y + 20 * s), new Point(center.X + 50 * s, y + 20 * s), color, t + 1);
        AddLine(list, new Point(center.X, y + 20 * s), center, color, t);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Circle, X = center.X - r, Y = center.Y - r, Width = r * 2, Height = r * 2, StrokeColorHex = color, FillColorHex = "#FFF1F5F9", StrokeThickness = t });

        // Left rope with weight m
        AddLine(list, new Point(center.X - r, center.Y), new Point(center.X - r, center.Y + 95 * s), color, t);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = center.X - r - 24 * s, Y = center.Y + 95 * s, Width = 48 * s, Height = 38 * s, StrokeColorHex = color, FillColorHex = "#FFDBEAFE", StrokeThickness = t });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = center.X - r, Y = center.Y + 133 * s, Width = 2, Height = 45 * s, ControlPoints = { new(center.X - r, center.Y + 133 * s), new(center.X - r, center.Y + 178 * s) }, StrokeColorHex = "#FFDC2626", StrokeThickness = t });

        // Right pulling rope with F
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = center.X + r, Y = center.Y, Width = 45 * s, Height = 120 * s, ControlPoints = { new(center.X + r, center.Y), new(center.X + r + 42 * s, center.Y + 120 * s) }, StrokeColorHex = "#FF1D4ED8", StrokeThickness = t });

        AddLabel(list, "m", center.X - r - 6, center.Y + 104 * s, 15, "#FF1E40AF");
        AddLabel(list, "P", center.X - r + 10 * s, center.Y + 150 * s, 15, "#FFDC2626");
        AddLabel(list, "F", center.X + r + 35 * s, center.Y + 75 * s, 16, "#FF1D4ED8");
    }

    private static void BuildCircuit(List<BoardElement> list, double x, double y, double s, string color, double t, bool parallel)
    {
        if (!parallel)
        {
            var baseCircuit = PhysicsDiagramBuilder.BuildPhysicsSymbol(PhysicsSymbolKind.CircuitComplete, x, y, s, color, t);
            list.AddRange(baseCircuit);
            AddLabel(list, "Mạch nối tiếp: I = I₁ = I₂, U = U₁ + U₂", x, y + 235 * s, 14, "#FF059669");
            return;
        }

        double w = 320 * s, h = 210 * s;
        double topY = y + 30 * s, midY = y + 120 * s, botY = y + h;
        double batL = x + w * 0.45, batR = x + w * 0.55;
        double resL = x + w * 0.34, resR = x + w * 0.66;

        // Top wire split cleanly at battery
        AddLine(list, new Point(x, topY), new Point(batL, topY), color, t);
        AddLine(list, new Point(batR, topY), new Point(x + w, topY), color, t);
        AddLine(list, new Point(x, topY), new Point(x, botY), color, t);
        AddLine(list, new Point(x + w, topY), new Point(x + w, botY), color, t);

        // Middle branch R1 & Bottom branch R2 (wires stop at resistor boundaries)
        AddLine(list, new Point(x, midY), new Point(resL, midY), color, t);
        AddLine(list, new Point(resR, midY), new Point(x + w, midY), color, t);
        AddLine(list, new Point(x, botY), new Point(resL, botY), color, t);
        AddLine(list, new Point(resR, botY), new Point(x + w, botY), color, t);

        // Battery on top
        AddLine(list, new Point(batL, topY - 18 * s), new Point(batL, topY + 18 * s), "#FFDC2626", t);
        AddLine(list, new Point(batR, topY - 10 * s), new Point(batR, topY + 10 * s), color, t + 2.0);

        // Resistors R1 & R2 with centered labels
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = resL, Y = midY - 14 * s, Width = resR - resL, Height = 28 * s, StrokeColorHex = "#FF1D4ED8", FillColorHex = "#FFDBEAFE", StrokeThickness = t });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = resL, Y = botY - 14 * s, Width = resR - resL, Height = 28 * s, StrokeColorHex = "#FF059669", FillColorHex = "#FFD1FAE5", StrokeThickness = t });

        list.Add(new TextElement { X = batL - 12 * s, Y = topY - 40 * s, Width = 24 * s, Height = 22, Text = "+", FontSize = 15, ColorHex = "#FFDC2626", IsBold = true, Alignment = "Center" });
        list.Add(new TextElement { X = batR - 12 * s, Y = topY - 40 * s, Width = 24 * s, Height = 22, Text = "−", FontSize = 15, ColorHex = color, IsBold = true, Alignment = "Center" });
        list.Add(new TextElement { X = resL, Y = midY - 14 * s, Width = resR - resL, Height = 28 * s, Text = "R₁", FontSize = 15, ColorHex = "#FF1D4ED8", IsBold = true, Alignment = "Center" });
        list.Add(new TextElement { X = resL, Y = botY - 14 * s, Width = resR - resL, Height = 28 * s, Text = "R₂", FontSize = 15, ColorHex = "#FF059669", IsBold = true, Alignment = "Center" });
    }

    private static void BuildOpticsInterface(List<BoardElement> list, double x, double y, double s, string color, double t, bool isRefraction)
    {
        var I = new Point(x + 160 * s, y + 120 * s);
        AddLine(list, new Point(x + 20 * s, I.Y), new Point(x + 300 * s, I.Y), color, t + 0.5);
        AddLine(list, new Point(I.X, y + 20 * s), new Point(I.X, y + 220 * s), "#FF64748B", Math.Max(1.6, t * 0.8), dashed: true);

        // Incident ray SI
        var S = new Point(x + 55 * s, y + 30 * s);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = S.X, Y = S.Y, Width = I.X - S.X, Height = I.Y - S.Y, ControlPoints = { new(S.X, S.Y), new(I.X, I.Y) }, StrokeColorHex = "#FFDC2626", StrokeThickness = t });

        if (isRefraction)
        {
            var R = new Point(x + 225 * s, y + 215 * s);
            list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = I.X, Y = I.Y, Width = R.X - I.X, Height = R.Y - I.Y, ControlPoints = { new(I.X, I.Y), new(R.X, R.Y) }, StrokeColorHex = "#FF1D4ED8", StrokeThickness = t });
            AddLabel(list, "r", I.X + 12 * s, I.Y + 45 * s, 15, "#FF1D4ED8");
        }
        else
        {
            var R = new Point(x + 265 * s, y + 30 * s);
            list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = I.X, Y = I.Y, Width = R.X - I.X, Height = I.Y - R.Y, ControlPoints = { new(I.X, I.Y), new(R.X, R.Y) }, StrokeColorHex = "#FF1D4ED8", StrokeThickness = t });
            AddLabel(list, "i'", I.X + 18 * s, I.Y - 45 * s, 15, "#FF1D4ED8");
        }

        AddLabel(list, "N", I.X + 6, y + 15 * s, 14, "#FF64748B");
        AddLabel(list, "N'", I.X + 6, y + 205 * s, 14, "#FF64748B");
        AddLabel(list, "I", I.X - 18, I.Y + 6, 15, color);
        AddLabel(list, "S", S.X - 16, S.Y - 12, 15, "#FFDC2626");
        AddLabel(list, "i", I.X - 24 * s, I.Y - 45 * s, 15, "#FFDC2626");
    }

    private static void BuildLensObjectImage(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        double ox = x + 195 * s, oy = y + 125 * s, f = 85 * s;
        // Optical axis & converging lens (both outward arrowheads ↑ and ↓)
        AddLine(list, new Point(x, oy), new Point(x + 390 * s, oy), color, t * 0.85);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = ox, Y = oy - 95 * s, Width = 2, Height = 190 * s, ControlPoints = { new(ox, oy + 95 * s), new(ox, oy - 95 * s) }, StrokeColorHex = "#FF0891B2", StrokeThickness = t + 0.6 });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = ox, Y = oy - 95 * s, Width = 2, Height = 190 * s, ControlPoints = { new(ox, oy - 95 * s), new(ox, oy + 95 * s) }, StrokeColorHex = "#FF0891B2", StrokeThickness = t + 0.6 });

        // Object AB at d = 1.6f
        double objX = ox - 135 * s, objH = 52 * s;
        var A = new Point(objX, oy);
        var B = new Point(objX, oy - objH);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = A.X, Y = B.Y, Width = 2, Height = objH, ControlPoints = { new(A.X, A.Y), new(B.X, B.Y) }, StrokeColorHex = "#FF1D4ED8", StrokeThickness = t + 0.6 });

        // Image A'B' via lens formula 1/d' = 1/f - 1/d => d' = d*f / (d - f)
        double d = 135 * s;
        double dPrime = d * f / (d - f);
        double imgH = objH * (dPrime / d);
        double imgX = ox + dPrime;
        var A1 = new Point(imgX, oy);
        var B1 = new Point(imgX, oy + imgH);
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Arrow, X = A1.X, Y = A1.Y, Width = 2, Height = imgH, ControlPoints = { new(A1.X, A1.Y), new(B1.X, B1.Y) }, StrokeColorHex = "#FF059669", StrokeThickness = t + 0.6 });

        // Two principal rays from B
        var lensHit = new Point(ox, B.Y);
        AddLine(list, B, lensHit, "#FFDC2626", Math.Max(1.6, t * 0.75));
        AddLine(list, lensHit, B1, "#FFDC2626", Math.Max(1.6, t * 0.75));
        AddLine(list, B, B1, "#FFD97706", Math.Max(1.6, t * 0.75));

        AddLabel(list, "O", ox - 14, oy + 4, 14, color);
        AddLabel(list, "F", ox - f - 6, oy + 4, 14, "#FFDC2626");
        AddLabel(list, "F'", ox + f - 6, oy - 22, 14, "#FFDC2626");
        AddLabel(list, "B", B.X - 8, B.Y - 22, 15, "#FF1D4ED8");
        AddLabel(list, "A", A.X - 8, A.Y + 4, 15, "#FF1D4ED8");
        AddLabel(list, "A'", A1.X - 8, A1.Y - 22, 15, "#FF059669");
        AddLabel(list, "B'", B1.X - 8, B1.Y + 4, 15, "#FF059669");
    }

    private static void BuildCommunicatingVessels(List<BoardElement> list, double x, double y, double s, string color, double t)
    {
        // U-tube communicating vessels with common liquid level
        double leftX = x + 40 * s, rightX = x + 210 * s, topY = y + 30 * s, botY = y + 185 * s, w = 54 * s;
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = leftX, Y = topY + 60 * s, Width = w, Height = botY - topY - 60 * s, StrokeColorHex = "#00000000", FillColorHex = "#FFBAE6FD" });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = rightX, Y = topY + 60 * s, Width = w, Height = botY - topY - 60 * s, StrokeColorHex = "#00000000", FillColorHex = "#FFBAE6FD" });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = leftX, Y = botY - 24 * s, Width = rightX - leftX + w, Height = 24 * s, StrokeColorHex = "#00000000", FillColorHex = "#FFBAE6FD" });

        AddLine(list, new Point(leftX, topY), new Point(leftX, botY), color, t);
        AddLine(list, new Point(leftX + w, topY), new Point(leftX + w, botY - 24 * s), color, t);
        AddLine(list, new Point(leftX + w, botY - 24 * s), new Point(rightX, botY - 24 * s), color, t);
        AddLine(list, new Point(rightX, topY), new Point(rightX, botY - 24 * s), color, t);
        AddLine(list, new Point(rightX + w, topY), new Point(rightX + w, botY), color, t);
        AddLine(list, new Point(leftX, botY), new Point(rightX + w, botY), color, t);

        AddLine(list, new Point(leftX - 15 * s, topY + 60 * s), new Point(rightX + w + 15 * s, topY + 60 * s), "#FFDC2626", Math.Max(1.6, t * 0.75), dashed: true);
        AddLabel(list, "Mặt thoáng cùng độ cao (p = d·h)", leftX + 20 * s, botY + 10 * s, 14, "#FF0369A1");
    }

    #endregion

    #region Helpers

    public static Solid3DElement CreateSolid3D(Solid3DKind kind, double worldX, double worldY, double scale, string strokeColorHex, double thickness) => new()
    {
        SolidKind = kind,
        X = worldX,
        Y = worldY,
        Width = 320 * scale,
        Height = 290 * scale,
        YawDegrees = 28.0,
        PitchDegrees = 22.0,
        StrokeColorHex = strokeColorHex,
        StrokeThickness = thickness
    };

    private static void AddLine(List<BoardElement> list, Point p1, Point p2, string color, double t, bool dashed = false)
    {
        list.Add(new ShapeElement
        {
            ShapeKind = dashed ? ShapeKind.DashedLine : ShapeKind.Line,
            IsDashed = dashed,
            X = Math.Min(p1.X, p2.X),
            Y = Math.Min(p1.Y, p2.Y),
            Width = Math.Max(2, Math.Abs(p2.X - p1.X)),
            Height = Math.Max(2, Math.Abs(p2.Y - p1.Y)),
            ControlPoints = { new InkPoint(p1.X, p1.Y), new InkPoint(p2.X, p2.Y) },
            StrokeColorHex = color,
            StrokeThickness = t
        });
    }

    private static void AddRightAngleMark(List<BoardElement> list, Point vertex, Point dirA, Point dirB, double size, string color)
    {
        Vector u = new Vector(dirA.X - vertex.X, dirA.Y - vertex.Y);
        Vector v = new Vector(dirB.X - vertex.X, dirB.Y - vertex.Y);
        if (u.Length < 1 || v.Length < 1) return;
        u.Normalize();
        v.Normalize();
        var p1 = vertex + u * size;
        var p2 = vertex + u * size + v * size;
        var p3 = vertex + v * size;
        AddLine(list, p1, p2, color, 1.8);
        AddLine(list, p2, p3, color, 1.8);
    }

    private static void AddLabel(List<BoardElement> list, string text, double x, double y, double fontSize, string color)
    {
        list.Add(new TextElement
        {
            X = x,
            Y = y,
            Width = Math.Max(28, text.Length * fontSize * 0.65 + 14),
            Height = fontSize + 10,
            Text = text,
            FontFamily = "Segoe UI",
            FontSize = fontSize,
            IsBold = true,
            ColorHex = color
        });
    }

    #endregion
}
