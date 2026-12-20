using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BHT.Core.Canvas;
using BHT.Core.Models;
using BHT.DrawingTools;
using BHT.InkEngine;
using BHT.PdfAndMedia;

namespace BHT.ExportEngine;

public static class BoardPageRenderer
{
    public static RenderTargetBitmap RenderPageToBitmap(BoardPage page, double scale = 1.5, int minWidth = 1600, int minHeight = 960)
    {
        WorldRect content = WorldRect.Empty;
        foreach (var s in page.Strokes) content = WorldRect.Union(content, s.Bounds);
        foreach (var e in page.Elements) content = WorldRect.Union(content, e.Bounds);

        double worldX = content.IsEmpty ? 0 : Math.Min(0, content.X - 60);
        double worldY = content.IsEmpty ? 0 : Math.Min(0, content.Y - 60);
        double worldW = content.IsEmpty ? minWidth : Math.Max(minWidth, content.Right - worldX + 60);
        double worldH = content.IsEmpty ? minHeight : Math.Max(minHeight, content.Bottom - worldY + 60);

        // Clamp max bitmap dimensions to avoid OOM on extreme world coordinates
        double effectiveScale = scale;
        if (worldW * effectiveScale > 4096) effectiveScale = 4096.0 / worldW;
        if (worldH * effectiveScale > 4096) effectiveScale = Math.Min(effectiveScale, 4096.0 / worldH);

        int pxW = Math.Max(100, (int)Math.Ceiling(worldW * effectiveScale));
        int pxH = Math.Max(100, (int)Math.Ceiling(worldH * effectiveScale));

        var transform = new InfiniteCanvasTransform
        {
            Zoom = effectiveScale,
            PanX = -worldX * effectiveScale,
            PanY = -worldY * effectiveScale
        };

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            BoardBackgroundRenderer.RenderBackground(dc, page, transform, pxW, pxH);

            var matrix = new Matrix(transform.Zoom, 0, 0, transform.Zoom, transform.PanX, transform.PanY);
            dc.PushTransform(new MatrixTransform(matrix));

            foreach (var el in page.Elements)
            {
                if (el is ShapeElement sh) ShapeRenderer.RenderShape(dc, sh);
                else if (el is Solid3DElement s3d) Solid3DRenderer.RenderSolid(dc, s3d);
                else ElementVisualRenderer.RenderElement(dc, el);
            }

            foreach (var stroke in page.Strokes)
            {
                StrokeGeometryBuilder.DrawStroke(dc, stroke);
            }

            dc.Pop();
        }

        var rtb = new RenderTargetBitmap(pxW, pxH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    public static byte[] EncodePng(BitmapSource bmp)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    public static byte[] EncodeJpeg(BitmapSource bmp, int quality = 92)
    {
        var enc = new JpegBitmapEncoder { QualityLevel = quality };
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }
}
