using System.IO;
using System.Windows.Media.Imaging;
using BHT.Core.Models;
using PDFtoImage;

namespace BHT.PdfAndMedia;

public static class PdfImportService
{
    public static int GetPageCount(string pdfPath)
    {
        if (!File.Exists(pdfPath))
            throw new FileNotFoundException("Không tìm thấy tệp PDF.", pdfPath);
        using var fs = File.OpenRead(pdfPath);
        return Conversion.GetPageCount(fs, leaveOpen: false);
    }

    /// <summary>
    /// Imports every page of a PDF as a dedicated BoardPage so teachers can write, highlight, and solve exercises directly on each page.
    /// </summary>
    public static List<BoardPage> ImportPdfAsBoardPages(string pdfPath, int dpi = 150, int maxPages = 50)
    {
        int count = Math.Min(GetPageCount(pdfPath), maxPages);
        string baseName = Path.GetFileNameWithoutExtension(pdfPath);
        var pages = new List<BoardPage>(count);

        for (int i = 0; i < count; i++)
        {
            var pdfEl = RenderSinglePdfPageElement(pdfPath, i, 40, 40, dpi);
            var boardPage = new BoardPage
            {
                Title = $"{baseName} — Tr.{i + 1}",
                BackgroundStyle = BoardBackgroundStyle.Whiteboard
            };
            boardPage.Elements.Add(pdfEl);
            pages.Add(boardPage);
        }
        return pages;
    }

    /// <summary>
    /// Inserts PDF pages stacked vertically onto an existing BoardPage.
    /// </summary>
    public static List<PdfPageElement> ImportPdfOntoPage(BoardPage targetPage, string pdfPath, double startX, double startY, int dpi = 150, int maxPages = 20)
    {
        int count = Math.Min(GetPageCount(pdfPath), maxPages);
        var inserted = new List<PdfPageElement>(count);
        double curY = startY;

        for (int i = 0; i < count; i++)
        {
            var el = RenderSinglePdfPageElement(pdfPath, i, startX, curY, dpi);
            targetPage.Elements.Add(el);
            inserted.Add(el);
            curY += el.Height + 28;
        }
        return inserted;
    }

    public static PdfPageElement RenderSinglePdfPageElement(string pdfPath, int zeroBasedPageIndex, double worldX, double worldY, int dpi = 150)
    {
        using var fs = File.OpenRead(pdfPath);
        using var ms = new MemoryStream();
        Conversion.SavePng(ms, fs, page: zeroBasedPageIndex, leaveOpen: false, options: new RenderOptions(Dpi: dpi));
        byte[] pngBytes = ms.ToArray();

        ms.Position = 0;
        var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];

        double targetWidth = 820;
        double scale = frame.PixelWidth > 0 ? targetWidth / frame.PixelWidth : 1.0;
        double targetHeight = Math.Max(100, frame.PixelHeight * scale);

        return new PdfPageElement
        {
            X = worldX,
            Y = worldY,
            Width = targetWidth,
            Height = targetHeight,
            SourcePdfPath = pdfPath,
            PageNumber = zeroBasedPageIndex + 1,
            CachedPagePngBase64 = Convert.ToBase64String(pngBytes)
        };
    }
}
