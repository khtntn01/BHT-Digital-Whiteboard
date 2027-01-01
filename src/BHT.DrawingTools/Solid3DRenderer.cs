using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BHT.Core.Models;
using BHT.InkEngine;

namespace BHT.DrawingTools;

/// <summary>
/// Renders rotatable 3D solid geometry (pyramids, cuboids, prisms, cones, cylinders, spheres)
/// with real-time 3D Euler projection, automatic hidden-line dashing, per-edge customization,
/// and baking into independent editable ShapeElements/TextElements.
/// </summary>
public static class Solid3DRenderer
{
    private readonly record struct Vec3(double X, double Y, double Z);
    private readonly record struct ProjPt(Point Screen, double ViewX, double ViewY, double ViewZ);

    private sealed class DrawCollector
    {
        public DrawingContext? Dc { get; init; }
        public List<BoardElement>? Baked { get; init; }
        public Solid3DElement Source { get; init; } = null!;
        public Typeface Typeface { get; } = new("Segoe UI");

        public void DrawFilledPolygon(Point[] pts, Brush fillBrush)
        {
            if (Dc == null || pts.Length < 3) return;
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(pts[0], true, true);
                for (int i = 1; i < pts.Length; i++) ctx.LineTo(pts[i], false, false);
            }
            geo.Freeze();
            Dc.DrawGeometry(fillBrush, null, geo);
        }

        public static bool IsAuxiliaryEdgeKey(Solid3DKind kind, string edgeKey)
        {
            if (edgeKey is "SO" or "BM" or "SG" or "Axis" or "Radius")
                return true;
            if (edgeKey is "AC" or "BD")
                return kind is Solid3DKind.PyramidSquareRegular or Solid3DKind.PyramidSquarePerpSA;
            return false;
        }

        public void DrawStyledSegment(string edgeKey, Point p1, Point p2, string defaultColor, double defaultThickness, bool autoDashed)
        {
            if (Source.HiddenEdges.Contains(edgeKey)) return;
            bool hasCustomEdge = Source.EdgeStyles.TryGetValue(edgeKey, out var custom);
            if (!Source.ShowAuxiliaryLines && IsAuxiliaryEdgeKey(Source.SolidKind, edgeKey) && !hasCustomEdge)
                return;

            string color = defaultColor;
            double thickness = defaultThickness;
            bool dashed = autoDashed;

            if (hasCustomEdge && custom != null)
            {
                if (!string.IsNullOrWhiteSpace(custom.ColorHex)) color = custom.ColorHex!;
                if (custom.Thickness.HasValue) thickness = Math.Clamp(custom.Thickness.Value, 0.8, 16);
                if (custom.DashOverride.HasValue) dashed = custom.DashOverride.Value;
            }

            if (Dc != null)
            {
                var brush = StrokeGeometryBuilder.CreateFrozenBrush(color, Source.Opacity);
                var pen = new Pen(brush, thickness)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                if (dashed) pen.DashStyle = new DashStyle(new[] { 4.2, 3.2 }, 0);
                pen.Freeze();
                Dc.DrawLine(pen, p1, p2);
            }

            if (Baked != null)
            {
                Baked.Add(new ShapeElement
                {
                    ShapeKind = dashed ? ShapeKind.DashedLine : ShapeKind.Line,
                    IsDashed = dashed,
                    X = Math.Min(p1.X, p2.X),
                    Y = Math.Min(p1.Y, p2.Y),
                    Width = Math.Max(2, Math.Abs(p2.X - p1.X)),
                    Height = Math.Max(2, Math.Abs(p2.Y - p1.Y)),
                    ControlPoints = { new InkPoint(p1.X, p1.Y), new InkPoint(p2.X, p2.Y) },
                    StrokeColorHex = color,
                    StrokeThickness = thickness,
                    Opacity = Source.Opacity
                });
            }
        }

        public void DrawRightAngle(Point v, Point a, Point b, double size, string colorHex)
        {
            var va = new Vector(a.X - v.X, a.Y - v.Y);
            var vb = new Vector(b.X - v.X, b.Y - v.Y);
            if (va.Length < 1 || vb.Length < 1) return;
            va.Normalize();
            vb.Normalize();
            var p1 = v + va * size;
            var p2 = v + va * size + vb * size;
            var p3 = v + vb * size;
            DrawRawLine(p1, p2, colorHex, 1.6);
            DrawRawLine(p2, p3, colorHex, 1.6);
        }

        private void DrawRawLine(Point p1, Point p2, string colorHex, double thickness)
        {
            if (Dc != null)
            {
                var brush = StrokeGeometryBuilder.CreateFrozenBrush(colorHex, Source.Opacity);
                var pen = new Pen(brush, thickness);
                pen.Freeze();
                Dc.DrawLine(pen, p1, p2);
            }
            if (Baked != null)
            {
                Baked.Add(new ShapeElement
                {
                    ShapeKind = ShapeKind.Line,
                    X = Math.Min(p1.X, p2.X),
                    Y = Math.Min(p1.Y, p2.Y),
                    Width = Math.Max(2, Math.Abs(p2.X - p1.X)),
                    Height = Math.Max(2, Math.Abs(p2.Y - p1.Y)),
                    ControlPoints = { new InkPoint(p1.X, p1.Y), new InkPoint(p2.X, p2.Y) },
                    StrokeColorHex = colorHex,
                    StrokeThickness = thickness,
                    Opacity = Source.Opacity
                });
            }
        }

        public void DrawLabel(string text, double x, double y, double fontSize, string colorHex)
        {
            if (Source.HiddenLabels.Contains(text)) return;
            string display = Source.LabelOverrides.TryGetValue(text, out var renamed) && !string.IsNullOrWhiteSpace(renamed)
                ? renamed
                : text;

            if (Dc != null)
            {
                var brush = StrokeGeometryBuilder.CreateFrozenBrush(colorHex, Source.Opacity);
                var ft = new FormattedText(display, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(Typeface.FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    fontSize, brush, 1.0);
                Dc.DrawText(ft, new Point(x, y));
            }
            if (Baked != null)
            {
                Baked.Add(new TextElement
                {
                    X = x - 4,
                    Y = y - 4,
                    Width = Math.Max(32, display.Length * fontSize * 0.7 + 16),
                    Height = fontSize + 14,
                    Text = display,
                    FontFamily = "Segoe UI",
                    FontSize = fontSize,
                    IsBold = true,
                    ColorHex = colorHex
                });
            }
        }

        public void DrawRadialLabel(string text, Point vertex, double cx, double cy, double fontSize, string colorHex)
        {
            var dir = new Vector(vertex.X - cx, vertex.Y - cy);
            if (dir.Length < 1) dir = new Vector(0, -1);
            dir.Normalize();
            var pos = vertex + dir * 16 - new Vector(6, 9);
            DrawLabel(text, pos.X, pos.Y, fontSize, colorHex);
        }
    }

    public static IReadOnlyList<string> GetVertexKeys(Solid3DKind kind) => kind switch
    {
        Solid3DKind.PyramidSquareRegular => new[] { "S", "A", "B", "C", "D", "O" },
        Solid3DKind.PyramidSquarePerpSA => new[] { "S", "A", "B", "C", "D" },
        Solid3DKind.PyramidTriangleRegular => new[] { "S", "A", "B", "C", "G" },
        Solid3DKind.Cuboid => new[] { "A", "B", "C", "D", "A'", "B'", "C'", "D'" },
        Solid3DKind.TriangularPrism => new[] { "A", "B", "C", "A'", "B'", "C'" },
        Solid3DKind.Cone => new[] { "S", "O", "r", "h" },
        Solid3DKind.Cylinder => new[] { "O'", "O", "r", "h" },
        Solid3DKind.Sphere => new[] { "O", "R" },
        _ => Array.Empty<string>()
    };

    public static IReadOnlyList<(string Key, string DisplayName)> GetEdgeDefinitions(Solid3DKind kind) => kind switch
    {
        Solid3DKind.PyramidSquareRegular => new[]
        {
            ("SA", "Cạnh bên SA"), ("SB", "Cạnh bên SB"), ("SC", "Cạnh bên SC"), ("SD", "Cạnh bên SD"),
            ("AB", "Cạnh đáy AB"), ("BC", "Cạnh đáy BC"), ("CD", "Cạnh đáy CD"), ("AD", "Cạnh đáy DA"),
            ("AC", "Đường chéo AC"), ("BD", "Đường chéo BD"), ("SO", "Đường cao SO")
        },
        Solid3DKind.PyramidSquarePerpSA => new[]
        {
            ("SA", "Cạnh cao SA"), ("SB", "Cạnh bên SB"), ("SC", "Cạnh bên SC"), ("SD", "Cạnh bên SD"),
            ("AB", "Cạnh đáy AB"), ("BC", "Cạnh đáy BC"), ("CD", "Cạnh đáy CD"), ("AD", "Cạnh đáy DA")
        },
        Solid3DKind.PyramidTriangleRegular => new[]
        {
            ("SA", "Cạnh bên SA"), ("SB", "Cạnh bên SB"), ("SC", "Cạnh bên SC"),
            ("AB", "Cạnh đáy AB"), ("BC", "Cạnh đáy BC"), ("AC", "Cạnh đáy AC"),
            ("BM", "Trung tuyến BM"), ("SG", "Đường cao SG")
        },
        Solid3DKind.Cuboid => new[]
        {
            ("AA'", "Cạnh bên AA'"), ("BB'", "Cạnh bên BB'"), ("CC'", "Cạnh bên CC'"), ("DD'", "Cạnh bên DD'"),
            ("AB", "Cạnh đáy AB"), ("BC", "Cạnh đáy BC"), ("CD", "Cạnh đáy CD"), ("AD", "Cạnh đáy AD"),
            ("A'B'", "Cạnh trên A'B'"), ("B'C'", "Cạnh trên B'C'"), ("C'D'", "Cạnh trên C'D'"), ("A'D'", "Cạnh trên A'D'")
        },
        Solid3DKind.TriangularPrism => new[]
        {
            ("AA'", "Cạnh bên AA'"), ("BB'", "Cạnh bên BB'"), ("CC'", "Cạnh bên CC'"),
            ("AB", "Cạnh đáy AB"), ("BC", "Cạnh đáy BC"), ("AC", "Cạnh đáy AC"),
            ("A'B'", "Cạnh trên A'B'"), ("B'C'", "Cạnh trên B'C'"), ("A'C'", "Cạnh trên A'C'")
        },
        Solid3DKind.Cone => new[]
        {
            ("Base", "Đường tròn đáy"), ("SlantLeft", "Đường sinh trái"), ("SlantRight", "Đường sinh phải"),
            ("SO", "Đường cao SO"), ("Radius", "Bán kính r")
        },
        Solid3DKind.Cylinder => new[]
        {
            ("TopBase", "Đáy trên"), ("BottomBase", "Đáy dưới"),
            ("SideLeft", "Đường sinh trái"), ("SideRight", "Đường sinh phải"),
            ("Axis", "Trục OO'"), ("Radius", "Bán kính r")
        },
        Solid3DKind.Sphere => new[]
        {
            ("Outer", "Đường tròn bao"), ("Equator", "Vòng xích đạo"),
            ("Meridian", "Vòng kinh tuyến"), ("Radius", "Bán kính R")
        },
        _ => Array.Empty<(string, string)>()
    };

    public static void RenderSolid(DrawingContext dc, Solid3DElement el)
    {
        var collector = new DrawCollector { Dc = dc, Source = el };
        ExecuteGeometry(el, collector);
    }

    public static List<BoardElement> BakeToElements(Solid3DElement el)
    {
        var list = new List<BoardElement>();
        var collector = new DrawCollector { Baked = list, Source = el };
        ExecuteGeometry(el, collector);
        return list;
    }

    private static void ExecuteGeometry(Solid3DElement el, DrawCollector col)
    {
        var fillBrush = StrokeGeometryBuilder.CreateFrozenBrush(el.FillColorHex, el.Opacity);
        double pad = 22.0;
        double usableW = Math.Max(40, el.Width - pad * 2);
        double usableH = Math.Max(40, el.Height - pad * 2);
        double cx = el.X + el.Width * 0.5;
        double cy = el.Y + el.Height * 0.5;
        double rx = usableW * 0.44;
        double ry = usableH * 0.44;
        double yaw = el.YawDegrees * Math.PI / 180.0;
        double pitch = el.PitchDegrees * Math.PI / 180.0;
        double roll = el.RollDegrees * Math.PI / 180.0;

        switch (el.SolidKind)
        {
            case Solid3DKind.PyramidSquareRegular:
                BuildSquarePyramid(col, el, cx, cy, rx, ry, yaw, pitch, roll, fillBrush, perpAtA: false);
                break;
            case Solid3DKind.PyramidSquarePerpSA:
                BuildSquarePyramid(col, el, cx, cy, rx, ry, yaw, pitch, roll, fillBrush, perpAtA: true);
                break;
            case Solid3DKind.PyramidTriangleRegular:
                BuildTriangularPyramid(col, el, cx, cy, rx, ry, yaw, pitch, roll, fillBrush);
                break;
            case Solid3DKind.Cuboid:
                BuildCuboid(col, el, cx, cy, rx, ry, yaw, pitch, roll, fillBrush);
                break;
            case Solid3DKind.TriangularPrism:
                BuildTriangularPrism(col, el, cx, cy, rx, ry, yaw, pitch, roll, fillBrush);
                break;
            case Solid3DKind.Cone:
                BuildCone(col, el, cx, cy, rx, ry, yaw, pitch, roll, fillBrush);
                break;
            case Solid3DKind.Cylinder:
                BuildCylinder(col, el, cx, cy, rx, ry, yaw, pitch, roll);
                break;
            case Solid3DKind.Sphere:
                BuildSphere(col, el, cx, cy, Math.Min(rx, ry) * 1.05, yaw, pitch, roll, fillBrush);
                break;
        }
    }

    private static ProjPt Project(Vec3 v, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll = 0)
    {
        double cyaw = Math.Cos(yaw), syaw = Math.Sin(yaw);
        double x1 = v.X * cyaw + v.Z * syaw;
        double z1 = -v.X * syaw + v.Z * cyaw;

        double cpitch = Math.Cos(pitch), spitch = Math.Sin(pitch);
        double y2 = v.Y * cpitch - z1 * spitch;
        double z2 = v.Y * spitch + z1 * cpitch;

        double croll = Math.Cos(roll), sroll = Math.Sin(roll);
        double x3 = x1 * croll - y2 * sroll;
        double y3 = x1 * sroll + y2 * croll;

        return new ProjPt(new Point(cx + x3 * rx, cy - y3 * ry), x3, y3, z2);
    }

    private static string EdgeKey(string[] labels, int u, int v)
    {
        string a = labels[u], b = labels[v];
        // Normalize edge keys to match GetEdgeDefinitions (e.g. "SA", "AA'", "A'B'", "AB", "AD")
        if (a == "S") return "S" + b;
        if (b == "S") return "S" + a;
        if (a.Length == 1 && b == a + "'") return a + b;
        if (b.Length == 1 && a == b + "'") return b + a;
        return string.CompareOrdinal(a, b) <= 0 ? a + b : b + a;
    }

    private static void DrawPolyhedron(
        DrawCollector col,
        Solid3DElement el,
        Vec3[] vertices,
        string[] labels,
        int[][] facesCcwOutward,
        double cx, double cy, double rx, double ry, double yaw, double pitch, double roll,
        Brush fillBrush,
        out ProjPt[] proj)
    {
        var pts = new ProjPt[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            pts[i] = Project(vertices[i], cx, cy, rx, ry, yaw, pitch, roll);
        proj = pts;

        bool[] faceVisible = new bool[facesCcwOutward.Length];
        for (int f = 0; f < facesCcwOutward.Length; f++)
        {
            var face = facesCcwOutward[f];
            var a = pts[face[0]];
            var b = pts[face[1]];
            var c = pts[face[2]];
            double nz = (b.ViewX - a.ViewX) * (c.ViewY - a.ViewY) - (b.ViewY - a.ViewY) * (c.ViewX - a.ViewX);
            faceVisible[f] = nz > 1e-4;
        }

        for (int f = 0; f < facesCcwOutward.Length; f++)
        {
            if (!faceVisible[f]) continue;
            var face = facesCcwOutward[f];
            col.DrawFilledPolygon(face.Select(idx => pts[idx].Screen).ToArray(), fillBrush);
        }

        var edgeVis = new Dictionary<(int, int), bool>();
        for (int f = 0; f < facesCcwOutward.Length; f++)
        {
            var face = facesCcwOutward[f];
            for (int k = 0; k < face.Length; k++)
            {
                int u = face[k];
                int v = face[(k + 1) % face.Length];
                var key = u < v ? (u, v) : (v, u);
                edgeVis[key] = edgeVis.TryGetValue(key, out bool cur) ? (cur || faceVisible[f]) : faceVisible[f];
            }
        }

        foreach (var kv in edgeVis)
        {
            string eKey = EdgeKey(labels, kv.Key.Item1, kv.Key.Item2);
            col.DrawStyledSegment(eKey, proj[kv.Key.Item1].Screen, proj[kv.Key.Item2].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: !kv.Value);
        }

        if (el.ShowLabels)
        {
            for (int i = 0; i < vertices.Length; i++)
                col.DrawRadialLabel(labels[i], proj[i].Screen, cx, cy, 15, el.StrokeColorHex);
        }
    }

    private static void BuildSquarePyramid(
        DrawCollector col, Solid3DElement el, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll, Brush fillBrush, bool perpAtA)
    {
        var verts = new[]
        {
            new Vec3(-0.92, -0.72, -0.92), // A
            new Vec3(-0.92, -0.72,  0.92), // B
            new Vec3( 0.92, -0.72,  0.92), // C
            new Vec3( 0.92, -0.72, -0.92), // D
            perpAtA ? new Vec3(-0.92, 1.05, -0.92) : new Vec3(0, 1.05, 0) // S
        };
        int[][] faces =
        {
            new[] { 0, 3, 2, 1 },
            new[] { 4, 0, 1 },
            new[] { 4, 1, 2 },
            new[] { 4, 2, 3 },
            new[] { 4, 3, 0 }
        };
        string[] labels = { "A", "B", "C", "D", "S" };
        DrawPolyhedron(col, el, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, roll, fillBrush, out var proj);

        if (!perpAtA)
        {
            var oProj = Project(new Vec3(0, -0.72, 0), cx, cy, rx, ry, yaw, pitch, roll);
            double auxT = Math.Max(1.5, el.StrokeThickness * 0.72);
            col.DrawStyledSegment("AC", proj[0].Screen, proj[2].Screen, "#FF64748B", auxT, autoDashed: true);
            col.DrawStyledSegment("BD", proj[1].Screen, proj[3].Screen, "#FF64748B", auxT, autoDashed: true);
            col.DrawStyledSegment("SO", proj[4].Screen, oProj.Screen, "#FFDC2626", Math.Max(1.8, el.StrokeThickness * 0.9), autoDashed: true);
            bool soShown = !el.HiddenEdges.Contains("SO") && (el.ShowAuxiliaryLines || el.EdgeStyles.ContainsKey("SO"));
            if (soShown)
                col.DrawRightAngle(oProj.Screen, proj[4].Screen, proj[2].Screen, 10, "#FFDC2626");
            if (el.ShowLabels && (el.ShowAuxiliaryLines || !el.HiddenLabels.Contains("O")))
                col.DrawLabel("O", oProj.Screen.X - 6, oProj.Screen.Y + 4, 14, "#FFDC2626");
        }
        else if (el.ShowAuxiliaryLines)
        {
            col.DrawRightAngle(proj[0].Screen, proj[4].Screen, proj[3].Screen, 11, "#FFDC2626");
            col.DrawRightAngle(proj[0].Screen, proj[4].Screen, proj[1].Screen, 9, "#FFDC2626");
        }
    }

    private static void BuildTriangularPyramid(
        DrawCollector col, Solid3DElement el, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll, Brush fillBrush)
    {
        var verts = new[]
        {
            new Vec3(-1.0, -0.72, -0.58), // A
            new Vec3( 0.0, -0.72,  1.05), // B
            new Vec3( 1.0, -0.72, -0.58), // C
            new Vec3( 0.0,  1.05, -0.04)  // S
        };
        int[][] faces =
        {
            new[] { 0, 2, 1 },
            new[] { 3, 0, 1 },
            new[] { 3, 1, 2 },
            new[] { 3, 2, 0 }
        };
        string[] labels = { "A", "B", "C", "S" };
        DrawPolyhedron(col, el, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, roll, fillBrush, out var proj);

        var gProj = Project(new Vec3(0, -0.72, -0.04), cx, cy, rx, ry, yaw, pitch, roll);
        var mProj = Project(new Vec3(0, -0.72, -0.58), cx, cy, rx, ry, yaw, pitch, roll);
        col.DrawStyledSegment("BM", proj[1].Screen, mProj.Screen, "#FF64748B", Math.Max(1.5, el.StrokeThickness * 0.72), autoDashed: true);
        col.DrawStyledSegment("SG", proj[3].Screen, gProj.Screen, "#FFDC2626", Math.Max(1.8, el.StrokeThickness * 0.9), autoDashed: true);
        bool sgShown = !el.HiddenEdges.Contains("SG") && (el.ShowAuxiliaryLines || el.EdgeStyles.ContainsKey("SG"));
        if (sgShown)
            col.DrawRightAngle(gProj.Screen, proj[3].Screen, proj[2].Screen, 10, "#FFDC2626");
        if (el.ShowLabels && (el.ShowAuxiliaryLines || !el.HiddenLabels.Contains("G")))
            col.DrawLabel("G", gProj.Screen.X - 15, gProj.Screen.Y - 2, 14, "#FFDC2626");
    }

    private static void BuildCuboid(
        DrawCollector col, Solid3DElement el, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll, Brush fillBrush)
    {
        double w = 0.88, h = 0.85, d = 0.72;
        var verts = new[]
        {
            new Vec3(-w, -h, -d), new Vec3(-w, -h, d), new Vec3(w, -h, d), new Vec3(w, -h, -d),
            new Vec3(-w,  h, -d), new Vec3(-w,  h, d), new Vec3(w,  h, d), new Vec3(w,  h, -d)
        };
        int[][] faces =
        {
            new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 },
            new[] { 1, 2, 6, 5 }, new[] { 3, 0, 4, 7 },
            new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }
        };
        string[] labels = { "A", "B", "C", "D", "A'", "B'", "C'", "D'" };
        DrawPolyhedron(col, el, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, roll, fillBrush, out _);
    }

    private static void BuildTriangularPrism(
        DrawCollector col, Solid3DElement el, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll, Brush fillBrush)
    {
        double h = 0.88;
        var verts = new[]
        {
            new Vec3(-0.95, -h, -0.58), new Vec3(0.0, -h, 0.98), new Vec3(0.95, -h, -0.58),
            new Vec3(-0.95,  h, -0.58), new Vec3(0.0,  h, 0.98), new Vec3(0.95,  h, -0.58)
        };
        int[][] faces =
        {
            new[] { 0, 2, 1 }, new[] { 3, 4, 5 },
            new[] { 0, 1, 4, 3 }, new[] { 1, 2, 5, 4 }, new[] { 2, 0, 3, 5 }
        };
        string[] labels = { "A", "B", "C", "A'", "B'", "C'" };
        DrawPolyhedron(col, el, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, roll, fillBrush, out _);
    }

    private static void BuildCone(
        DrawCollector col, Solid3DElement el, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll, Brush fillBrush)
    {
        var S = Project(new Vec3(0, 1.05, 0), cx, cy, rx, ry, yaw, pitch, roll);
        var O = Project(new Vec3(0, -0.78, 0), cx, cy, rx, ry, yaw, pitch, roll);
        var rPt = Project(new Vec3(0.95, -0.78, 0), cx, cy, rx, ry, yaw, pitch, roll);

        const int segs = 48;
        var basePts = new ProjPt[segs];
        double minX = double.MaxValue, maxX = double.MinValue;
        int leftIdx = 0, rightIdx = 0;

        for (int i = 0; i < segs; i++)
        {
            double ang = i * 2 * Math.PI / segs;
            basePts[i] = Project(new Vec3(0.95 * Math.Cos(ang), -0.78, 0.95 * Math.Sin(ang)), cx, cy, rx, ry, yaw, pitch, roll);
            if (basePts[i].Screen.X < minX) { minX = basePts[i].Screen.X; leftIdx = i; }
            if (basePts[i].Screen.X > maxX) { maxX = basePts[i].Screen.X; rightIdx = i; }
        }

        col.DrawFilledPolygon(basePts.Select(p => p.Screen).ToArray(), fillBrush);

        bool bottomFacingCamera = Math.Sin(pitch) < 0;
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            bool frontHalf = (basePts[i].ViewZ + basePts[next].ViewZ) * 0.5 >= 0;
            col.DrawStyledSegment("Base", basePts[i].Screen, basePts[next].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: !(bottomFacingCamera || frontHalf));
        }

        col.DrawStyledSegment("SlantLeft", S.Screen, basePts[leftIdx].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: false);
        col.DrawStyledSegment("SlantRight", S.Screen, basePts[rightIdx].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: false);
        col.DrawStyledSegment("SO", S.Screen, O.Screen, "#FFDC2626", Math.Max(1.8, el.StrokeThickness * 0.9), autoDashed: true);
        col.DrawStyledSegment("Radius", O.Screen, rPt.Screen, "#FF1D4ED8", Math.Max(1.5, el.StrokeThickness * 0.72), autoDashed: true);
        bool soShown = !el.HiddenEdges.Contains("SO") && (el.ShowAuxiliaryLines || el.EdgeStyles.ContainsKey("SO"));
        if (soShown)
            col.DrawRightAngle(O.Screen, S.Screen, rPt.Screen, 10, "#FFDC2626");

        if (el.ShowLabels)
        {
            col.DrawRadialLabel("S", S.Screen, cx, cy, 16, el.StrokeColorHex);
            if (el.ShowAuxiliaryLines || !el.HiddenLabels.Contains("O"))
                col.DrawLabel("O", O.Screen.X - 15, O.Screen.Y + 3, 14, "#FFDC2626");
            if (el.ShowAuxiliaryLines && !el.HiddenEdges.Contains("Radius"))
                col.DrawLabel("r", (O.Screen.X + rPt.Screen.X) * 0.5, O.Screen.Y - 18, 14, el.StrokeColorHex);
            if (soShown)
                col.DrawLabel("h", (O.Screen.X + S.Screen.X) * 0.5 - 14, (O.Screen.Y + S.Screen.Y) * 0.5, 14, "#FFDC2626");
        }
    }

    private static void BuildCylinder(
        DrawCollector col, Solid3DElement el, double cx, double cy, double rx, double ry, double yaw, double pitch, double roll)
    {
        var Otop = Project(new Vec3(0, 0.88, 0), cx, cy, rx, ry, yaw, pitch, roll);
        var Obot = Project(new Vec3(0, -0.88, 0), cx, cy, rx, ry, yaw, pitch, roll);
        var rPt = Project(new Vec3(0.92, -0.88, 0), cx, cy, rx, ry, yaw, pitch, roll);

        const int segs = 48;
        var topPts = new ProjPt[segs];
        var botPts = new ProjPt[segs];
        double minX = double.MaxValue, maxX = double.MinValue;
        int leftIdx = 0, rightIdx = 0;

        for (int i = 0; i < segs; i++)
        {
            double ang = i * 2 * Math.PI / segs;
            double vx = 0.92 * Math.Cos(ang), vz = 0.92 * Math.Sin(ang);
            topPts[i] = Project(new Vec3(vx, 0.88, vz), cx, cy, rx, ry, yaw, pitch, roll);
            botPts[i] = Project(new Vec3(vx, -0.88, vz), cx, cy, rx, ry, yaw, pitch, roll);
            if (botPts[i].Screen.X < minX) { minX = botPts[i].Screen.X; leftIdx = i; }
            if (botPts[i].Screen.X > maxX) { maxX = botPts[i].Screen.X; rightIdx = i; }
        }

        bool topVisible = Math.Sin(pitch) >= 0;
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            bool frontTop = (topPts[i].ViewZ + topPts[next].ViewZ) * 0.5 >= 0;
            bool frontBot = (botPts[i].ViewZ + botPts[next].ViewZ) * 0.5 >= 0;
            col.DrawStyledSegment("TopBase", topPts[i].Screen, topPts[next].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: !(topVisible || frontTop));
            col.DrawStyledSegment("BottomBase", botPts[i].Screen, botPts[next].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: !(!topVisible || frontBot));
        }

        col.DrawStyledSegment("SideLeft", topPts[leftIdx].Screen, botPts[leftIdx].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: false);
        col.DrawStyledSegment("SideRight", topPts[rightIdx].Screen, botPts[rightIdx].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: false);
        col.DrawStyledSegment("Axis", Otop.Screen, Obot.Screen, "#FFDC2626", Math.Max(1.8, el.StrokeThickness * 0.9), autoDashed: true);
        col.DrawStyledSegment("Radius", Obot.Screen, rPt.Screen, "#FF1D4ED8", Math.Max(1.5, el.StrokeThickness * 0.72), autoDashed: true);
        bool axisShown = !el.HiddenEdges.Contains("Axis") && (el.ShowAuxiliaryLines || el.EdgeStyles.ContainsKey("Axis"));
        if (axisShown)
            col.DrawRightAngle(Obot.Screen, Otop.Screen, rPt.Screen, 10, "#FFDC2626");

        if (el.ShowLabels)
        {
            if (axisShown) col.DrawLabel("O'", Otop.Screen.X - 6, Otop.Screen.Y - 22, 14, "#FFDC2626");
            if (el.ShowAuxiliaryLines || !el.HiddenLabels.Contains("O")) col.DrawLabel("O", Obot.Screen.X - 15, Obot.Screen.Y + 3, 14, "#FFDC2626");
            if (el.ShowAuxiliaryLines && !el.HiddenEdges.Contains("Radius")) col.DrawLabel("r", (Obot.Screen.X + rPt.Screen.X) * 0.5, Obot.Screen.Y - 18, 14, el.StrokeColorHex);
            if (axisShown) col.DrawLabel("h", (Otop.Screen.X + Obot.Screen.X) * 0.5 - 14, (Otop.Screen.Y + Obot.Screen.Y) * 0.5, 14, "#FFDC2626");
        }
    }

    private static void BuildSphere(
        DrawCollector col, Solid3DElement el, double cx, double cy, double r, double yaw, double pitch, double roll, Brush fillBrush)
    {
        if (col.Dc != null)
        {
            string color = el.EdgeStyles.TryGetValue("Outer", out var cs) && !string.IsNullOrWhiteSpace(cs.ColorHex)
                ? cs.ColorHex! : el.StrokeColorHex;
            double thick = el.EdgeStyles.TryGetValue("Outer", out var ts) && ts.Thickness.HasValue
                ? ts.Thickness.Value : el.StrokeThickness;
            var pen = new Pen(StrokeGeometryBuilder.CreateFrozenBrush(color, el.Opacity), thick);
            if (el.EdgeStyles.TryGetValue("Outer", out var ds) && ds.DashOverride == true)
                pen.DashStyle = new DashStyle(new[] { 4.2, 3.2 }, 0);
            pen.Freeze();
            col.Dc.DrawEllipse(fillBrush, pen, new Point(cx, cy), r, r);
        }
        if (col.Baked != null)
        {
            col.Baked.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.Circle,
                X = cx - r,
                Y = cy - r,
                Width = r * 2,
                Height = r * 2,
                StrokeColorHex = el.StrokeColorHex,
                FillColorHex = el.FillColorHex,
                StrokeThickness = el.StrokeThickness
            });
        }

        const int segs = 48;
        for (int loop = 0; loop < 2; loop++)
        {
            string key = loop == 0 ? "Equator" : "Meridian";
            var pts = new ProjPt[segs];
            for (int i = 0; i < segs; i++)
            {
                double ang = i * 2 * Math.PI / segs;
                var v = loop == 0 ? new Vec3(Math.Cos(ang), 0, Math.Sin(ang)) : new Vec3(Math.Cos(ang), Math.Sin(ang), 0);
                pts[i] = Project(v, cx, cy, r, r, yaw, pitch, roll);
            }
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                bool front = (pts[i].ViewZ + pts[next].ViewZ) * 0.5 >= 0;
                col.DrawStyledSegment(key, pts[i].Screen, pts[next].Screen, el.StrokeColorHex, el.StrokeThickness, autoDashed: !front);
            }
        }

        var rEnd = Project(new Vec3(0.85, 0.52, 0), cx, cy, r, r, yaw, pitch, roll);
        col.DrawStyledSegment("Radius", new Point(cx, cy), rEnd.Screen, "#FFDC2626", Math.Max(1.8, el.StrokeThickness * 0.9), autoDashed: true);
        if (el.ShowLabels)
        {
            if (el.ShowAuxiliaryLines || !el.HiddenLabels.Contains("O"))
                col.DrawLabel("O", cx - 15, cy - 4, 15, "#FFDC2626");
            if (!el.HiddenEdges.Contains("Radius") && (el.ShowAuxiliaryLines || el.EdgeStyles.ContainsKey("Radius")))
                col.DrawLabel("R", (cx + rEnd.Screen.X) * 0.5, (cy + rEnd.Screen.Y) * 0.5 - 16, 15, "#FFDC2626");
        }
    }
}
