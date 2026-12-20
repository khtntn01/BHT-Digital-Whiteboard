using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BHT.Core.Canvas;
using BHT.Core.Models;

namespace BHT.InkEngine;

public static class BoardBackgroundRenderer
{
    private static readonly Dictionary<string, ImageSource> ImageCache = new();

    public static void RenderBackground(
        DrawingContext dc,
        BoardPage page,
        InfiniteCanvasTransform transform,
        double viewportWidth,
        double viewportHeight)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0) return;

        var bgRect = new Rect(0, 0, viewportWidth, viewportHeight);
        Color baseColor = page.BackgroundStyle switch
        {
            BoardBackgroundStyle.Blackboard => Color.FromRgb(22, 48, 38),
            BoardBackgroundStyle.LinedPaper => Color.FromRgb(255, 253, 245),
            BoardBackgroundStyle.PrimaryGrid => Color.FromRgb(255, 254, 248),
            BoardBackgroundStyle.Custom => StrokeGeometryBuilder.ParseColor(page.CustomBackgroundColorHex, 1.0),
            _ => Color.FromRgb(252, 253, 255)
        };

        var bgBrush = new SolidColorBrush(baseColor);
        bgBrush.Freeze();
        dc.DrawRectangle(bgBrush, null, bgRect);

        if (page.BackgroundStyle == BoardBackgroundStyle.Custom &&
            !string.IsNullOrWhiteSpace(page.CustomBackgroundImagePath) &&
            File.Exists(page.CustomBackgroundImagePath))
        {
            var img = LoadImage(page.CustomBackgroundImagePath);
            if (img != null)
            {
                dc.DrawImage(img, bgRect);
                return;
            }
        }

        if (page.BackgroundStyle == BoardBackgroundStyle.Whiteboard ||
            page.BackgroundStyle == BoardBackgroundStyle.Blackboard)
        {
            // Draw very subtle dot cues every 4*gridSpacing on Whiteboard/Blackboard to give spatial orientation on infinite canvas
            DrawSubtleSpatialDots(dc, page, transform, viewportWidth, viewportHeight,
                page.BackgroundStyle == BoardBackgroundStyle.Blackboard
                    ? Color.FromArgb(35, 255, 255, 255)
                    : Color.FromArgb(24, 100, 116, 139));
            return;
        }

        double spacing = Math.Max(12, page.GridSpacing);
        // Adapt visual density when zoomed far out
        double screenStep = spacing * transform.Zoom;
        while (screenStep < 10)
        {
            spacing *= 2;
            screenStep = spacing * transform.Zoom;
        }

        transform.ScreenToWorld(0, 0, out double wLeft, out double wTop);
        transform.ScreenToWorld(viewportWidth, viewportHeight, out double wRight, out double wBottom);

        double startX = Math.Floor(wLeft / spacing) * spacing;
        double startY = Math.Floor(wTop / spacing) * spacing;

        switch (page.BackgroundStyle)
        {
            case BoardBackgroundStyle.LinedPaper:
                DrawHorizontalLines(dc, transform, viewportWidth, wTop, wBottom, startY, spacing,
                    Color.FromArgb(95, 148, 184, 226));
                // Left red margin line in world space at X = 90
                transform.WorldToScreen(90, 0, out double marginX, out _);
                if (marginX >= 0 && marginX <= viewportWidth)
                {
                    var marginPen = CreatePen(Color.FromArgb(140, 239, 68, 68), 1.3);
                    dc.DrawLine(marginPen, new Point(marginX, 0), new Point(marginX, viewportHeight));
                }
                break;

            case BoardBackgroundStyle.SquareGrid:
                DrawGridLines(dc, transform, viewportWidth, viewportHeight, startX, wRight, startY, wBottom, spacing,
                    Color.FromArgb(80, 148, 163, 184));
                break;

            case BoardBackgroundStyle.PrimaryGrid:
                DrawPrimaryOlyGrid(dc, transform, viewportWidth, viewportHeight, startX, wRight, startY, wBottom, spacing);
                break;

            case BoardBackgroundStyle.DottedPaper:
                DrawDotsGrid(dc, transform, startX, wRight, startY, wBottom, spacing,
                    Color.FromArgb(135, 100, 116, 139));
                break;
        }
    }

    private static void DrawSubtleSpatialDots(
        DrawingContext dc, BoardPage page, InfiniteCanvasTransform transform,
        double vw, double vh, Color color)
    {
        double spacing = Math.Max(48, page.GridSpacing * 2);
        while (spacing * transform.Zoom < 28) spacing *= 2;
        transform.ScreenToWorld(0, 0, out double wL, out double wT);
        transform.ScreenToWorld(vw, vh, out double wR, out double wB);
        double sx = Math.Floor(wL / spacing) * spacing;
        double sy = Math.Floor(wT / spacing) * spacing;
        DrawDotsGrid(dc, transform, sx, wR, sy, wB, spacing, color, 1.1);
    }

    private static void DrawHorizontalLines(
        DrawingContext dc, InfiniteCanvasTransform transform, double viewportWidth,
        double wTop, double wBottom, double startY, double spacing, Color color)
    {
        var pen = CreatePen(color, 1.0);
        for (double wy = startY; wy <= wBottom; wy += spacing)
        {
            transform.WorldToScreen(0, wy, out _, out double sy);
            dc.DrawLine(pen, new Point(0, sy), new Point(viewportWidth, sy));
        }
    }

    private static void DrawGridLines(
        DrawingContext dc, InfiniteCanvasTransform transform, double vw, double vh,
        double startX, double wRight, double startY, double wBottom, double spacing, Color color)
    {
        var minorPen = CreatePen(color, 0.8);
        var majorPen = CreatePen(Color.FromArgb((byte)Math.Min(255, color.A + 45), color.R, color.G, color.B), 1.3);

        int idx = (int)Math.Round(startX / spacing);
        for (double wx = startX; wx <= wRight; wx += spacing, idx++)
        {
            transform.WorldToScreen(wx, 0, out double sx, out _);
            dc.DrawLine(idx % 5 == 0 ? majorPen : minorPen, new Point(sx, 0), new Point(sx, vh));
        }

        int idy = (int)Math.Round(startY / spacing);
        for (double wy = startY; wy <= wBottom; wy += spacing, idy++)
        {
            transform.WorldToScreen(0, wy, out _, out double sy);
            dc.DrawLine(idy % 5 == 0 ? majorPen : minorPen, new Point(0, sy), new Point(vw, sy));
        }
    }

    private static void DrawPrimaryOlyGrid(
        DrawingContext dc, InfiniteCanvasTransform transform, double vw, double vh,
        double startX, double wRight, double startY, double wBottom, double spacing)
    {
        // Vietnamese Ô ly: major 4x4 square block (4 sub-cells per ô ly)
        double sub = spacing * 0.5;
        while (sub * transform.Zoom < 8) sub *= 2;

        var minorPen = CreatePen(Color.FromArgb(65, 96, 165, 250), 0.7);
        var majorPen = CreatePen(Color.FromArgb(145, 37, 99, 235), 1.3);

        double sx0 = Math.Floor(startX / sub) * sub;
        int ix = (int)Math.Round(sx0 / sub);
        for (double wx = sx0; wx <= wRight; wx += sub, ix++)
        {
            transform.WorldToScreen(wx, 0, out double sx, out _);
            dc.DrawLine(((ix % 4 + 4) % 4) == 0 ? majorPen : minorPen, new Point(sx, 0), new Point(sx, vh));
        }

        double sy0 = Math.Floor(startY / sub) * sub;
        int iy = (int)Math.Round(sy0 / sub);
        for (double wy = sy0; wy <= wBottom; wy += sub, iy++)
        {
            transform.WorldToScreen(0, wy, out _, out double sy);
            dc.DrawLine(((iy % 4 + 4) % 4) == 0 ? majorPen : minorPen, new Point(0, sy), new Point(vw, sy));
        }
    }

    private static void DrawDotsGrid(
        DrawingContext dc, InfiniteCanvasTransform transform,
        double startX, double wRight, double startY, double wBottom, double spacing, Color color, double radius = 1.4)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        for (double wx = startX; wx <= wRight; wx += spacing)
        {
            transform.WorldToScreen(wx, 0, out double sx, out _);
            for (double wy = startY; wy <= wBottom; wy += spacing)
            {
                transform.WorldToScreen(0, wy, out _, out double sy);
                dc.DrawEllipse(brush, null, new Point(sx, sy), radius, radius);
            }
        }
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private static ImageSource? LoadImage(string path)
    {
        if (ImageCache.TryGetValue(path, out var cached)) return cached;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            ImageCache[path] = bmp;
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
