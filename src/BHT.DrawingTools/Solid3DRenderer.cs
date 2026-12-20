using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BHT.Core.Models;
using BHT.InkEngine;

namespace BHT.DrawingTools;

/// <summary>
/// Renders rotatable 3D solid geometry (pyramids, cuboids, prisms, cones, cylinders, spheres)
/// with real-time 3D Euler projection (Yaw + Pitch) and automatic back-face hidden-line dashing.
/// </summary>
public static class Solid3DRenderer
{
    private readonly record struct Vec3(double X, double Y, double Z);
    private readonly record struct ProjPt(Point Screen, double ViewX, double ViewY, double ViewZ);

    public static void RenderSolid(DrawingContext dc, Solid3DElement el)
    {
        var strokeBrush = StrokeGeometryBuilder.CreateFrozenBrush(el.StrokeColorHex, el.Opacity);
        var fillBrush = StrokeGeometryBuilder.CreateFrozenBrush(el.FillColorHex, el.Opacity);
        var redBrush = StrokeGeometryBuilder.CreateFrozenBrush("#FFDC2626", el.Opacity);
        var slateBrush = StrokeGeometryBuilder.CreateFrozenBrush("#FF64748B", el.Opacity);

        var solidPen = new Pen(strokeBrush, el.StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        solidPen.Freeze();

        var dashedPen = new Pen(strokeBrush, el.StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            DashStyle = new DashStyle(new[] { 4.2, 3.2 }, 0)
        };
        dashedPen.Freeze();

        var heightPen = new Pen(redBrush, Math.Max(1.8, el.StrokeThickness * 0.9))
        {
            DashStyle = new DashStyle(new[] { 4.0, 3.0 }, 0)
        };
        heightPen.Freeze();

        var auxPen = new Pen(slateBrush, Math.Max(1.5, el.StrokeThickness * 0.72))
        {
            DashStyle = new DashStyle(new[] { 3.5, 3.0 }, 0)
        };
        auxPen.Freeze();

        double pad = 22.0;
        double usableW = Math.Max(40, el.Width - pad * 2);
        double usableH = Math.Max(40, el.Height - pad * 2);
        double cx = el.X + el.Width * 0.5;
        double cy = el.Y + el.Height * 0.5;
        double rx = usableW * 0.44;
        double ry = usableH * 0.44;

        double yaw = el.YawDegrees * Math.PI / 180.0;
        double pitch = el.PitchDegrees * Math.PI / 180.0;
        var typeface = new Typeface("Segoe UI");

        switch (el.SolidKind)
        {
            case Solid3DKind.PyramidSquareRegular:
                RenderSquarePyramid(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, heightPen, auxPen, fillBrush, strokeBrush, redBrush, typeface, perpAtA: false);
                break;
            case Solid3DKind.PyramidSquarePerpSA:
                RenderSquarePyramid(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, heightPen, auxPen, fillBrush, strokeBrush, redBrush, typeface, perpAtA: true);
                break;
            case Solid3DKind.PyramidTriangleRegular:
                RenderTriangularPyramid(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, heightPen, auxPen, fillBrush, strokeBrush, redBrush, typeface);
                break;
            case Solid3DKind.Cuboid:
                RenderCuboid(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, fillBrush, strokeBrush, typeface);
                break;
            case Solid3DKind.TriangularPrism:
                RenderTriangularPrism(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, fillBrush, strokeBrush, typeface);
                break;
            case Solid3DKind.Cone:
                RenderCone(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, heightPen, auxPen, fillBrush, strokeBrush, redBrush, typeface);
                break;
            case Solid3DKind.Cylinder:
                RenderCylinder(dc, cx, cy, rx, ry, yaw, pitch, el.ShowLabels, solidPen, dashedPen, heightPen, auxPen, fillBrush, strokeBrush, redBrush, typeface);
                break;
            case Solid3DKind.Sphere:
                RenderSphere(dc, cx, cy, Math.Min(rx, ry) * 1.05, yaw, pitch, el.ShowLabels, solidPen, dashedPen, heightPen, fillBrush, strokeBrush, redBrush, typeface);
                break;
        }
    }

    private static ProjPt Project(Vec3 v, double cx, double cy, double rx, double ry, double yaw, double pitch)
    {
        double cyaw = Math.Cos(yaw), syaw = Math.Sin(yaw);
        double x1 = v.X * cyaw + v.Z * syaw;
        double z1 = -v.X * syaw + v.Z * cyaw;

        double cpitch = Math.Cos(pitch), spitch = Math.Sin(pitch);
        double y2 = v.Y * cpitch - z1 * spitch;
        double z2 = v.Y * spitch + z1 * cpitch;

        return new ProjPt(new Point(cx + x1 * rx, cy - y2 * ry), x1, y2, z2);
    }

    private static void RenderPolyhedron(
        DrawingContext dc,
        Vec3[] vertices,
        string[] labels,
        int[][] facesCcwOutward,
        double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels,
        Pen solidPen, Pen dashedPen, Brush fillBrush, Brush labelBrush, Typeface tf,
        out ProjPt[] proj)
    {
        proj = new ProjPt[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            proj[i] = Project(vertices[i], cx, cy, rx, ry, yaw, pitch);

        // Determine front-facing status via 2D view-space signed area (outward normal Z > 0)
        bool[] faceVisible = new bool[facesCcwOutward.Length];
        for (int f = 0; f < facesCcwOutward.Length; f++)
        {
            var face = facesCcwOutward[f];
            var a = proj[face[0]];
            var b = proj[face[1]];
            var c = proj[face[2]];
            double nz = (b.ViewX - a.ViewX) * (c.ViewY - a.ViewY) - (b.ViewY - a.ViewY) * (c.ViewX - a.ViewX);
            faceVisible[f] = nz > 1e-4;
        }

        // Subtle shading on visible front faces
        for (int f = 0; f < facesCcwOutward.Length; f++)
        {
            if (!faceVisible[f]) continue;
            var face = facesCcwOutward[f];
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(proj[face[0]].Screen, true, true);
                for (int k = 1; k < face.Length; k++)
                    ctx.LineTo(proj[face[k]].Screen, false, false);
            }
            geo.Freeze();
            dc.DrawGeometry(fillBrush, null, geo);
        }

        // Gather unique edges & classify as visible if >=1 adjacent face is front-facing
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
            var p1 = proj[kv.Key.Item1].Screen;
            var p2 = proj[kv.Key.Item2].Screen;
            dc.DrawLine(kv.Value ? solidPen : dashedPen, p1, p2);
        }

        if (showLabels)
        {
            for (int i = 0; i < vertices.Length; i++)
                DrawRadialLabel(dc, labels[i], proj[i].Screen, cx, cy, 15, labelBrush, tf);
        }
    }

    private static void RenderSquarePyramid(
        DrawingContext dc, double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Pen heightPen, Pen auxPen,
        Brush fillBrush, Brush labelBrush, Brush redBrush, Typeface tf, bool perpAtA)
    {
        // A(-1,-0.75,-1), B(-1,-0.75,1), C(1,-0.75,1), D(1,-0.75,-1), S=(0, 1.05, 0) or above A
        var verts = new[]
        {
            new Vec3(-0.92, -0.72, -0.92), // 0: A
            new Vec3(-0.92, -0.72,  0.92), // 1: B
            new Vec3( 0.92, -0.72,  0.92), // 2: C
            new Vec3( 0.92, -0.72, -0.92), // 3: D
            perpAtA ? new Vec3(-0.92, 1.05, -0.92) : new Vec3(0, 1.05, 0) // 4: S
        };
        int[][] faces =
        {
            new[] { 0, 3, 2, 1 }, // bottom (outward normal -Y)
            new[] { 4, 0, 1 },    // S-A-B
            new[] { 4, 1, 2 },    // S-B-C
            new[] { 4, 2, 3 },    // S-C-D
            new[] { 4, 3, 0 }     // S-D-A
        };
        string[] labels = { "A", "B", "C", "D", "S" };

        RenderPolyhedron(dc, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, showLabels, solidPen, dashedPen, fillBrush, labelBrush, tf, out var proj);

        if (!perpAtA)
        {
            var oProj = Project(new Vec3(0, -0.72, 0), cx, cy, rx, ry, yaw, pitch);
            dc.DrawLine(auxPen, proj[0].Screen, proj[2].Screen);
            dc.DrawLine(auxPen, proj[1].Screen, proj[3].Screen);
            dc.DrawLine(heightPen, proj[4].Screen, oProj.Screen);
            DrawRightAngle(dc, oProj.Screen, proj[4].Screen, proj[2].Screen, 10, redBrush);
            if (showLabels) DrawLabel(dc, "O", oProj.Screen.X - 6, oProj.Screen.Y + 4, 14, redBrush, tf);
        }
        else
        {
            DrawRightAngle(dc, proj[0].Screen, proj[4].Screen, proj[3].Screen, 11, redBrush);
            DrawRightAngle(dc, proj[0].Screen, proj[4].Screen, proj[1].Screen, 9, redBrush);
        }
    }

    private static void RenderTriangularPyramid(
        DrawingContext dc, double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Pen heightPen, Pen auxPen,
        Brush fillBrush, Brush labelBrush, Brush redBrush, Typeface tf)
    {
        var verts = new[]
        {
            new Vec3(-1.0, -0.72, -0.58), // 0: A
            new Vec3( 0.0, -0.72,  1.05), // 1: B
            new Vec3( 1.0, -0.72, -0.58), // 2: C
            new Vec3( 0.0,  1.05, -0.04)  // 3: S (above centroid G)
        };
        int[][] faces =
        {
            new[] { 0, 2, 1 },
            new[] { 3, 0, 1 },
            new[] { 3, 1, 2 },
            new[] { 3, 2, 0 }
        };
        string[] labels = { "A", "B", "C", "S" };
        RenderPolyhedron(dc, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, showLabels, solidPen, dashedPen, fillBrush, labelBrush, tf, out var proj);

        var gProj = Project(new Vec3(0, -0.72, -0.04), cx, cy, rx, ry, yaw, pitch);
        var mProj = Project(new Vec3(0, -0.72, -0.58), cx, cy, rx, ry, yaw, pitch);
        dc.DrawLine(auxPen, proj[1].Screen, mProj.Screen);
        dc.DrawLine(heightPen, proj[3].Screen, gProj.Screen);
        DrawRightAngle(dc, gProj.Screen, proj[3].Screen, proj[2].Screen, 10, redBrush);
        if (showLabels) DrawLabel(dc, "G", gProj.Screen.X - 15, gProj.Screen.Y - 2, 14, redBrush, tf);
    }

    private static void RenderCuboid(
        DrawingContext dc, double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Brush fillBrush, Brush labelBrush, Typeface tf)
    {
        double w = 0.88, h = 0.85, d = 0.72;
        var verts = new[]
        {
            new Vec3(-w, -h, -d), // 0: A
            new Vec3(-w, -h,  d), // 1: B
            new Vec3( w, -h,  d), // 2: C
            new Vec3( w, -h, -d), // 3: D
            new Vec3(-w,  h, -d), // 4: A'
            new Vec3(-w,  h,  d), // 5: B'
            new Vec3( w,  h,  d), // 6: C'
            new Vec3( w,  h, -d)  // 7: D'
        };
        int[][] faces =
        {
            new[] { 0, 3, 2, 1 }, // bottom
            new[] { 4, 5, 6, 7 }, // top
            new[] { 1, 2, 6, 5 }, // front
            new[] { 3, 0, 4, 7 }, // back
            new[] { 0, 1, 5, 4 }, // left
            new[] { 2, 3, 7, 6 }  // right
        };
        string[] labels = { "A", "B", "C", "D", "A'", "B'", "C'", "D'" };
        RenderPolyhedron(dc, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, showLabels, solidPen, dashedPen, fillBrush, labelBrush, tf, out _);
    }

    private static void RenderTriangularPrism(
        DrawingContext dc, double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Brush fillBrush, Brush labelBrush, Typeface tf)
    {
        double h = 0.88;
        var verts = new[]
        {
            new Vec3(-0.95, -h, -0.58), // 0: A
            new Vec3( 0.0,  -h,  0.98), // 1: B
            new Vec3( 0.95, -h, -0.58), // 2: C
            new Vec3(-0.95,  h, -0.58), // 3: A'
            new Vec3( 0.0,   h,  0.98), // 4: B'
            new Vec3( 0.95,  h, -0.58)  // 5: C'
        };
        int[][] faces =
        {
            new[] { 0, 2, 1 },
            new[] { 3, 4, 5 },
            new[] { 0, 1, 4, 3 },
            new[] { 1, 2, 5, 4 },
            new[] { 2, 0, 3, 5 }
        };
        string[] labels = { "A", "B", "C", "A'", "B'", "C'" };
        RenderPolyhedron(dc, verts, labels, faces, cx, cy, rx, ry, yaw, pitch, showLabels, solidPen, dashedPen, fillBrush, labelBrush, tf, out _);
    }

    private static void RenderCone(
        DrawingContext dc, double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Pen heightPen, Pen auxPen,
        Brush fillBrush, Brush labelBrush, Brush redBrush, Typeface tf)
    {
        var S = Project(new Vec3(0, 1.05, 0), cx, cy, rx, ry, yaw, pitch);
        var O = Project(new Vec3(0, -0.78, 0), cx, cy, rx, ry, yaw, pitch);
        var rPt = Project(new Vec3(0.95, -0.78, 0), cx, cy, rx, ry, yaw, pitch);

        // Draw circular base rim via 64 rotated 3D points so pitch/yaw tilt works continuously
        const int segs = 64;
        var basePts = new ProjPt[segs];
        double minX = double.MaxValue, maxX = double.MinValue;
        int leftIdx = 0, rightIdx = 0;

        for (int i = 0; i < segs; i++)
        {
            double ang = i * 2 * Math.PI / segs;
            basePts[i] = Project(new Vec3(0.95 * Math.Cos(ang), -0.78, 0.95 * Math.Sin(ang)), cx, cy, rx, ry, yaw, pitch);
            if (basePts[i].Screen.X < minX) { minX = basePts[i].Screen.X; leftIdx = i; }
            if (basePts[i].Screen.X > maxX) { maxX = basePts[i].Screen.X; rightIdx = i; }
        }

        // Subtle fill
        var baseGeo = new StreamGeometry();
        using (var ctx = baseGeo.Open())
        {
            ctx.BeginFigure(basePts[0].Screen, true, true);
            for (int i = 1; i < segs; i++) ctx.LineTo(basePts[i].Screen, false, false);
        }
        baseGeo.Freeze();
        dc.DrawGeometry(fillBrush, null, baseGeo);

        bool bottomFacingCamera = Math.Sin(pitch) < 0;
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            bool frontHalf = (basePts[i].ViewZ + basePts[next].ViewZ) * 0.5 >= 0;
            dc.DrawLine((bottomFacingCamera || frontHalf) ? solidPen : dashedPen, basePts[i].Screen, basePts[next].Screen);
        }

        dc.DrawLine(solidPen, S.Screen, basePts[leftIdx].Screen);
        dc.DrawLine(solidPen, S.Screen, basePts[rightIdx].Screen);
        dc.DrawLine(heightPen, S.Screen, O.Screen);
        dc.DrawLine(auxPen, O.Screen, rPt.Screen);
        DrawRightAngle(dc, O.Screen, S.Screen, rPt.Screen, 10, redBrush);

        if (showLabels)
        {
            DrawRadialLabel(dc, "S", S.Screen, cx, cy, 16, labelBrush, tf);
            DrawLabel(dc, "O", O.Screen.X - 15, O.Screen.Y + 3, 14, redBrush, tf);
            DrawLabel(dc, "r", (O.Screen.X + rPt.Screen.X) * 0.5, O.Screen.Y - 18, 14, labelBrush, tf);
            DrawLabel(dc, "h", (O.Screen.X + S.Screen.X) * 0.5 - 14, (O.Screen.Y + S.Screen.Y) * 0.5, 14, redBrush, tf);
        }
    }

    private static void RenderCylinder(
        DrawingContext dc, double cx, double cy, double rx, double ry, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Pen heightPen, Pen auxPen,
        Brush fillBrush, Brush labelBrush, Brush redBrush, Typeface tf)
    {
        var Otop = Project(new Vec3(0, 0.88, 0), cx, cy, rx, ry, yaw, pitch);
        var Obot = Project(new Vec3(0, -0.88, 0), cx, cy, rx, ry, yaw, pitch);
        var rPt = Project(new Vec3(0.92, -0.88, 0), cx, cy, rx, ry, yaw, pitch);

        const int segs = 64;
        var topPts = new ProjPt[segs];
        var botPts = new ProjPt[segs];
        double minX = double.MaxValue, maxX = double.MinValue;
        int leftIdx = 0, rightIdx = 0;

        for (int i = 0; i < segs; i++)
        {
            double ang = i * 2 * Math.PI / segs;
            double vx = 0.92 * Math.Cos(ang), vz = 0.92 * Math.Sin(ang);
            topPts[i] = Project(new Vec3(vx, 0.88, vz), cx, cy, rx, ry, yaw, pitch);
            botPts[i] = Project(new Vec3(vx, -0.88, vz), cx, cy, rx, ry, yaw, pitch);
            if (botPts[i].Screen.X < minX) { minX = botPts[i].Screen.X; leftIdx = i; }
            if (botPts[i].Screen.X > maxX) { maxX = botPts[i].Screen.X; rightIdx = i; }
        }

        bool topVisible = Math.Sin(pitch) >= 0;
        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            bool frontTop = (topPts[i].ViewZ + topPts[next].ViewZ) * 0.5 >= 0;
            bool frontBot = (botPts[i].ViewZ + botPts[next].ViewZ) * 0.5 >= 0;
            dc.DrawLine((topVisible || frontTop) ? solidPen : dashedPen, topPts[i].Screen, topPts[next].Screen);
            dc.DrawLine((!topVisible || frontBot) ? solidPen : dashedPen, botPts[i].Screen, botPts[next].Screen);
        }

        dc.DrawLine(solidPen, topPts[leftIdx].Screen, botPts[leftIdx].Screen);
        dc.DrawLine(solidPen, topPts[rightIdx].Screen, botPts[rightIdx].Screen);
        dc.DrawLine(heightPen, Otop.Screen, Obot.Screen);
        dc.DrawLine(auxPen, Obot.Screen, rPt.Screen);
        DrawRightAngle(dc, Obot.Screen, Otop.Screen, rPt.Screen, 10, redBrush);

        if (showLabels)
        {
            DrawLabel(dc, "O'", Otop.Screen.X - 6, Otop.Screen.Y - 22, 14, redBrush, tf);
            DrawLabel(dc, "O", Obot.Screen.X - 15, Obot.Screen.Y + 3, 14, redBrush, tf);
            DrawLabel(dc, "r", (Obot.Screen.X + rPt.Screen.X) * 0.5, Obot.Screen.Y - 18, 14, labelBrush, tf);
            DrawLabel(dc, "h", (Otop.Screen.X + Obot.Screen.X) * 0.5 - 14, (Otop.Screen.Y + Obot.Screen.Y) * 0.5, 14, redBrush, tf);
        }
    }

    private static void RenderSphere(
        DrawingContext dc, double cx, double cy, double r, double yaw, double pitch,
        bool showLabels, Pen solidPen, Pen dashedPen, Pen heightPen,
        Brush fillBrush, Brush labelBrush, Brush redBrush, Typeface tf)
    {
        dc.DrawEllipse(fillBrush, solidPen, new Point(cx, cy), r, r);

        // Equator + prime meridian in 3D space rotating with yaw & pitch
        const int segs = 64;
        for (int loop = 0; loop < 2; loop++)
        {
            var pts = new ProjPt[segs];
            for (int i = 0; i < segs; i++)
            {
                double ang = i * 2 * Math.PI / segs;
                var v = loop == 0
                    ? new Vec3(Math.Cos(ang), 0, Math.Sin(ang))   // equator
                    : new Vec3(Math.Cos(ang), Math.Sin(ang), 0);  // meridian
                pts[i] = Project(v, cx, cy, r, r, yaw, pitch);
            }
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                bool front = (pts[i].ViewZ + pts[next].ViewZ) * 0.5 >= 0;
                dc.DrawLine(front ? solidPen : dashedPen, pts[i].Screen, pts[next].Screen);
            }
        }

        var rEnd = Project(new Vec3(0.85, 0.52, 0), cx, cy, r, r, yaw, pitch);
        dc.DrawLine(heightPen, new Point(cx, cy), rEnd.Screen);
        if (showLabels)
        {
            DrawLabel(dc, "O", cx - 15, cy - 4, 15, redBrush, tf);
            DrawLabel(dc, "R", (cx + rEnd.Screen.X) * 0.5, (cy + rEnd.Screen.Y) * 0.5 - 16, 15, redBrush, tf);
        }
    }

    private static void DrawRightAngle(DrawingContext dc, Point v, Point a, Point b, double size, Brush brush)
    {
        var va = new Vector(a.X - v.X, a.Y - v.Y);
        var vb = new Vector(b.X - v.X, b.Y - v.Y);
        if (va.Length < 1 || vb.Length < 1) return;
        va.Normalize();
        vb.Normalize();
        var pen = new Pen(brush, 1.6);
        pen.Freeze();
        var p1 = v + va * size;
        var p2 = v + va * size + vb * size;
        var p3 = v + vb * size;
        dc.DrawLine(pen, p1, p2);
        dc.DrawLine(pen, p2, p3);
    }

    private static void DrawRadialLabel(DrawingContext dc, string text, Point vertex, double cx, double cy, double fontSize, Brush brush, Typeface tf)
    {
        var dir = new Vector(vertex.X - cx, vertex.Y - cy);
        if (dir.Length < 1) dir = new Vector(0, -1);
        dir.Normalize();
        var pos = vertex + dir * 16 - new Vector(6, 9);
        DrawLabel(dc, text, pos.X, pos.Y, fontSize, brush, tf);
    }

    private static void DrawLabel(DrawingContext dc, string text, double x, double y, double fontSize, Brush brush, Typeface tf)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(tf.FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
            fontSize, brush, 1.0);
        dc.DrawText(ft, new Point(x, y));
    }
}
