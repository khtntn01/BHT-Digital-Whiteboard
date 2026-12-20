using System.IO;
using System.Text;
using BHT.Core.Models;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace BHT.PdfAndMedia;

public static class WordImportService
{
    public static List<TextElement> ImportDocxToTextElements(string docxPath, double startX = 60, double startY = 60)
    {
        if (!File.Exists(docxPath))
            throw new FileNotFoundException("Không tìm thấy tệp Word (.docx).", docxPath);

        var elements = new List<TextElement>();
        using var doc = WordprocessingDocument.Open(docxPath, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return elements;

        double curY = startY;
        var currentBlock = new StringBuilder();
        bool currentIsHeading = false;

        foreach (var child in body.ChildElements)
        {
            if (child is Paragraph p)
            {
                string text = p.InnerText?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(text)) continue;

                string? styleId = p.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
                bool isHeading = styleId != null && styleId.StartsWith("Heading", StringComparison.OrdinalIgnoreCase);

                if (isHeading)
                {
                    FlushBlock(elements, currentBlock, startX, ref curY, currentIsHeading);
                    currentIsHeading = true;
                    currentBlock.AppendLine(text);
                    FlushBlock(elements, currentBlock, startX, ref curY, true);
                    currentIsHeading = false;
                }
                else
                {
                    currentBlock.AppendLine(text);
                    if (currentBlock.Length > 420)
                        FlushBlock(elements, currentBlock, startX, ref curY, false);
                }
            }
            else if (child is Table table)
            {
                FlushBlock(elements, currentBlock, startX, ref curY, false);
                var tableText = new StringBuilder();
                foreach (var row in table.Elements<TableRow>())
                {
                    var cells = row.Elements<TableCell>().Select(c => c.InnerText.Trim());
                    tableText.AppendLine(string.Join("  |  ", cells));
                }
                if (tableText.Length > 0)
                {
                    var el = MediaImportService.CreateTextElement(
                        tableText.ToString().TrimEnd(), startX, curY, "#FF1E293B", 18, "Consolas");
                    el.BackgroundHex = "#FFF8FAFC";
                    elements.Add(el);
                    curY += el.Height + 18;
                }
            }
        }

        FlushBlock(elements, currentBlock, startX, ref curY, currentIsHeading);
        return elements;
    }

    private static void FlushBlock(List<TextElement> elements, StringBuilder sb, double x, ref double y, bool isHeading)
    {
        if (sb.Length == 0) return;
        string text = sb.ToString().TrimEnd();
        sb.Clear();
        if (string.IsNullOrWhiteSpace(text)) return;

        var el = MediaImportService.CreateTextElement(
            text, x, y,
            isHeading ? "#FF1E40AF" : "#FF111827",
            isHeading ? 28 : 20,
            "Segoe UI",
            bold: isHeading);
        elements.Add(el);
        y += el.Height + 14;
    }
}
