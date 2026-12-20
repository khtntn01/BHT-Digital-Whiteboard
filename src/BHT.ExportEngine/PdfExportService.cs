using System.IO;
using BHT.Core.Models;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;

namespace BHT.ExportEngine;

public static class PdfExportService
{
    public static void ExportDocumentToPdf(BoardDocument document, string filePath, bool activePageOnly = false)
    {
        using var pdf = new PdfDocument();
        pdf.Info.Title = document.Title;
        pdf.Info.Author = document.Author;
        pdf.Info.Subject = document.Subject;
        pdf.Info.Creator = "BHT Digital Whiteboard";

        var pages = activePageOnly
            ? new List<BoardPage> { document.ActivePage }
            : document.Pages;

        foreach (var page in pages)
        {
            var bmp = BoardPageRenderer.RenderPageToBitmap(page, scale: 1.4);
            byte[] pngBytes = BoardPageRenderer.EncodePng(bmp);

            var pdfPage = pdf.AddPage();
            // Match page aspect ratio (72 pt per inch, 96 px per inch -> 0.75 pt/px)
            pdfPage.Width = XUnit.FromPoint(bmp.PixelWidth * 0.75);
            pdfPage.Height = XUnit.FromPoint(bmp.PixelHeight * 0.75);

            using var gfx = XGraphics.FromPdfPage(pdfPage);
            using var xImg = XImage.FromStream(() => new MemoryStream(pngBytes));
            gfx.DrawImage(xImg, 0, 0, pdfPage.Width.Point, pdfPage.Height.Point);
        }

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        pdf.Save(filePath);
    }
}
