using System.IO;
using BHT.Core.Models;
using BHT.ExportEngine;
using BHT.PdfAndMedia;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace BHT.Tests;

public class Phase3PdfMediaExportTests
{
    [Fact]
    public void ExportPdf_Then_ImportPdfAsBoardPages_And_Annotate_WorksEndToEnd()
    {
        var doc = new BoardDocument { Title = "Bài tập Toán 9" };
        doc.ActivePage.Title = "Đề bài";
        doc.ActivePage.Elements.Add(MediaImportService.CreateTextElement(
            "Giải phương trình bậc hai: x² - 5x + 6 = 0", 60, 60, "#FF1E40AF", 26, bold: true));
        doc.ActivePage.Elements.Add(MediaImportService.CreateMathElement(
            @"x = \frac{5 \pm \sqrt{25 - 24}}{2}", 60, 130));
        doc.ActivePage.Strokes.Add(new StrokeData
        {
            ColorHex = "#FFDC2626",
            Thickness = 4.0,
            Points = { new InkPoint(60, 220), new InkPoint(220, 220), new InkPoint(300, 250) }
        });

        var p2 = new BoardPage { Title = "Hướng dẫn" };
        p2.Elements.Add(MediaImportService.CreateTextElement("Đáp án: x = 2 hoặc x = 3", 60, 60));
        doc.Pages.Add(p2);

        string pdfPath = Path.Combine(Path.GetTempPath(), $"bht_export_{Guid.NewGuid():N}.pdf");
        string pngPath = Path.Combine(Path.GetTempPath(), $"bht_export_{Guid.NewGuid():N}.png");
        string jpgPath = Path.Combine(Path.GetTempPath(), $"bht_export_{Guid.NewGuid():N}.jpg");

        try
        {
            // 1. Export multi-page PDF
            PdfExportService.ExportDocumentToPdf(doc, pdfPath, activePageOnly: false);
            Assert.True(File.Exists(pdfPath));
            Assert.True(new FileInfo(pdfPath).Length > 1000);

            // 2. Import that PDF back via PDFtoImage
            int pageCount = PdfImportService.GetPageCount(pdfPath);
            Assert.Equal(2, pageCount);

            var importedPages = PdfImportService.ImportPdfAsBoardPages(pdfPath, dpi: 110);
            Assert.Equal(2, importedPages.Count);
            Assert.Single(importedPages[0].Elements);
            Assert.IsType<PdfPageElement>(importedPages[0].Elements[0]);

            // 3. Annotate directly onto imported PDF page & export PNG/JPG
            importedPages[0].Strokes.Add(new StrokeData
            {
                PenType = PenType.Highlighter,
                ColorHex = "#FFFACC15",
                Thickness = 16,
                Opacity = 0.4,
                Points = { new InkPoint(80, 100), new InkPoint(340, 100) }
            });
            ImageExportService.ExportPageToPng(importedPages[0], pngPath);
            ImageExportService.ExportPageToJpg(importedPages[0], jpgPath);
            Assert.True(new FileInfo(pngPath).Length > 500);
            Assert.True(new FileInfo(jpgPath).Length > 500);
        }
        finally
        {
            foreach (var f in new[] { pdfPath, pngPath, jpgPath })
                if (File.Exists(f)) File.Delete(f);
        }
    }

    [Fact]
    public void WordImport_ExtractsVietnameseHeadingsAndParagraphs()
    {
        string docxPath = Path.Combine(Path.GetTempPath(), $"bht_word_{Guid.NewGuid():N}.docx");
        try
        {
            using (var wordDoc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
            {
                var mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document(new Body(
                    new Paragraph(
                        new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                        new Run(new Text("Chương I: Căn bậc hai"))),
                    new Paragraph(
                        new Run(new Text("Công thức hằng đẳng thức: √(A²) = |A| với mọi số thực A.")))
                ));
                mainPart.Document.Save();
            }

            var elements = WordImportService.ImportDocxToTextElements(docxPath);
            Assert.Equal(2, elements.Count);
            Assert.True(elements[0].IsBold);
            Assert.Contains("Căn bậc hai", elements[0].Text);
            Assert.Contains("√(A²)", elements[1].Text);
        }
        finally
        {
            if (File.Exists(docxPath)) File.Delete(docxPath);
        }
    }

    [Fact]
    public void SvgImport_ConvertsVectorSvgToImageElement()
    {
        string svgPath = Path.Combine(Path.GetTempPath(), $"bht_svg_{Guid.NewGuid():N}.svg");
        try
        {
            File.WriteAllText(svgPath,
                """<svg xmlns="http://www.w3.org/2000/svg" width="240" height="160"><circle cx="120" cy="80" r="60" fill="#2563eb"/></svg>""");
            var el = MediaImportService.CreateImageElementFromFile(svgPath, 50, 50);
            Assert.False(string.IsNullOrEmpty(el.Base64PngData));
            Assert.True(el.Width > 50);
        }
        finally
        {
            if (File.Exists(svgPath)) File.Delete(svgPath);
        }
    }
}
