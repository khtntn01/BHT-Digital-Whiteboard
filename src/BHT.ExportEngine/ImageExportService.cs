using System.IO;
using BHT.Core.Models;

namespace BHT.ExportEngine;

public static class ImageExportService
{
    public static void ExportPageToPng(BoardPage page, string filePath, double scale = 1.5)
    {
        var bmp = BoardPageRenderer.RenderPageToBitmap(page, scale);
        File.WriteAllBytes(filePath, BoardPageRenderer.EncodePng(bmp));
    }

    public static void ExportPageToJpg(BoardPage page, string filePath, double scale = 1.5, int quality = 92)
    {
        var bmp = BoardPageRenderer.RenderPageToBitmap(page, scale);
        File.WriteAllBytes(filePath, BoardPageRenderer.EncodeJpeg(bmp, quality));
    }
}
