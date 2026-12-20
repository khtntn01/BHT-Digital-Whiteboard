using System.IO;
using System.Windows;
using BHT.Core.Models;
using BHT.DocumentManager;
using BHT.DrawingTools;
using BHT.PdfAndMedia;

namespace BHT.ExportEngine;

public static class SampleLessonsGenerator
{
    public static void GenerateAllSamples(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var pytago = CreatePytagoLesson();
        ProjectSerializer.Save(pytago, Path.Combine(outputDirectory, "Bai_1_Dinh_Ly_Pytago_Toan_8.bhtwb"));

        var ohm = CreateOhmLesson();
        ProjectSerializer.Save(ohm, Path.Combine(outputDirectory, "Bai_2_Dinh_Luat_Om_Vat_Ly_9.bhtwb"));

        var worksheetDoc = CreateSamplePdfWorksheetDoc();
        PdfExportService.ExportDocumentToPdf(worksheetDoc, Path.Combine(outputDirectory, "Phieu_Bai_Tap_Mau_THCS.pdf"));
    }

    public static BoardDocument CreatePytagoLesson()
    {
        var doc = new BoardDocument
        {
            Title = "Bài 1: Định lý Pytago (Toán 8)",
            Subject = "Toán học THCS",
            Author = "BHT Digital Whiteboard"
        };

        // Page 1: Lý thuyết & Hình học
        var p1 = doc.Pages[0];
        p1.Title = "1. Định lý Pytago";
        p1.BackgroundStyle = BoardBackgroundStyle.SquareGrid;
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "CHƯƠNG II: ĐỊNH LÝ PYTAGO (TOÁN 8 THCS)", 60, 40, "#FF1E40AF", 28, bold: true));
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "Trong một tam giác vuông, bình phương cạnh huyền bằng tổng bình phương hai cạnh góc vuông.",
            60, 95, "#FF111827", 20));
        p1.Elements.Add(MediaImportService.CreateMathElement(
            @"c^2 = a^2 + b^2 \quad \Rightarrow \quad c = \sqrt{a^2 + b^2}", 60, 150, "#FFDC2626", 34));

        // Right triangle illustration
        p1.Elements.Add(ShapeRenderer.CreateFromDrag(
            ShapeKind.Triangle, new Point(100, 260), new Point(360, 440), "#FF1D4ED8", "#223B82F6", 3.5, false));
        p1.Elements.Add(MediaImportService.CreateTextElement("Ví dụ: a = 3 cm, b = 4 cm ⇒ c = 5 cm", 420, 310, "#FF059669", 22, bold: true));
        p1.Elements.Add(new MaskCurtainElement
        {
            X = 420, Y = 365, Width = 360, Height = 90,
            Label = "Nhấp đúp để xem lời giải chi tiết (c = √(3²+4²) = 5 cm)"
        });

        // Page 2: Nét viết tay mẫu (nghiêng nhẹ) để trải nghiệm AI Handwriting Beautifier
        var p2 = new BoardPage
        {
            Title = "2. Viết bảng & AI Làm đẹp chữ",
            BackgroundStyle = BoardBackgroundStyle.LinedPaper
        };
        p2.Elements.Add(MediaImportService.CreateTextElement(
            "👉 Chọn công cụ '✨ Xem trước & Làm đẹp' ở cột phải để thử làm đẹp nét viết tay dưới đây!",
            60, 40, "#FF0F766E", 18, bold: true));
        AddTiltedSampleStrokes(p2);
        doc.Pages.Add(p2);

        // Page 3: Trục tọa độ Oxy
        var p3 = new BoardPage
        {
            Title = "3. Đồ thị & Luyện tập",
            BackgroundStyle = BoardBackgroundStyle.SquareGrid
        };
        p3.Elements.Add(MediaImportService.CreateTextElement("Bài tập vận dụng: Biểu diễn điểm A(3; 4) và tính OA", 60, 40, "#FF1E40AF", 24, bold: true));
        p3.Elements.Add(ShapeRenderer.CreateFromDrag(
            ShapeKind.CoordinateAxis, new Point(120, 110), new Point(600, 510), "#FF1E293B", "#00000000", 2.5, false));
        doc.Pages.Add(p3);

        return doc;
    }

    public static BoardDocument CreateOhmLesson()
    {
        var doc = new BoardDocument
        {
            Title = "Bài 2: Định luật Ôm (Vật lý 9)",
            Subject = "Vật lý THCS",
            Author = "BHT Digital Whiteboard"
        };

        var p1 = doc.Pages[0];
        p1.Title = "Định luật Ôm";
        p1.BackgroundStyle = BoardBackgroundStyle.Blackboard;
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "BÀI 2: ĐỊNH LUẬT ÔM (VẬT LÝ 9)", 60, 40, "#FFFDE047", 28, bold: true));
        p1.Elements.Add(MediaImportService.CreateMathElement(
            @"I = \frac{U}{R}", 80, 110, "#FFFFFFFF", 42));
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "Trong đó:\n• I: Cường độ dòng điện (Ampe - A)\n• U: Hiệu điện thế (Vôn - V)\n• R: Điện trở dây dẫn (Ôm - Ω)",
            80, 210, "#FFE2E8F0", 20));
        p1.Elements.Add(ShapeRenderer.CreateFromDrag(
            ShapeKind.Rectangle, new Point(520, 130), new Point(820, 320), "#FF93C5FD", "#00000000", 3.0, false));
        p1.Elements.Add(ShapeRenderer.CreateFromDrag(
            ShapeKind.Circle, new Point(640, 105), new Point(690, 155), "#FFFACC15", "#44FACC15", 3.0, true));

        return doc;
    }

    private static BoardDocument CreateSamplePdfWorksheetDoc()
    {
        var doc = new BoardDocument { Title = "Phiếu Bài Tập Mẫu THCS" };
        var p1 = doc.Pages[0];
        p1.Title = "Phiếu Toán 8";
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "PHIẾU BÀI TẬP THỰC HÀNH — TOÁN 8", 80, 50, "#FF1E40AF", 26, bold: true));
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "Bài 1: Cho tam giác ABC vuông tại A, AB = 6 cm, AC = 8 cm.\nTính độ dài cạnh huyền BC và đường cao AH.",
            80, 120, "#FF111827", 20));
        p1.Elements.Add(MediaImportService.CreateTextElement(
            "Bài 2: Giải phương trình:  2x - 6 = 0  và  x² - 4x + 3 = 0",
            80, 240, "#FF111827", 20));

        var p2 = new BoardPage { Title = "Phiếu Vật lý 9" };
        p2.Elements.Add(MediaImportService.CreateTextElement(
            "PHIẾU BÀI TẬP THỰC HÀNH — VẬT LÝ 9", 80, 50, "#FF059669", 26, bold: true));
        p2.Elements.Add(MediaImportService.CreateTextElement(
            "Bài 1: Đặt hiệu điện thế U = 24V vào hai đầu điện trở R = 12Ω.\nTính cường độ dòng điện chạy qua điện trở.",
            80, 120, "#FF111827", 20));
        doc.Pages.Add(p2);
        return doc;
    }

    private static void AddTiltedSampleStrokes(BoardPage page)
    {
        static double BaseY(double x) => 220 + (x - 100) * 0.14;
        // "Toán 8" handwritten vector strokes
        // T
        page.Strokes.Add(LineStroke(120, BaseY(120) - 50, 120, BaseY(120)));
        page.Strokes.Add(LineStroke(102, BaseY(102) - 50, 138, BaseY(138) - 50));
        // o
        page.Strokes.Add(LoopStroke(158, BaseY(158) - 16, 13, 16));
        // á + sắc
        page.Strokes.Add(LoopStroke(194, BaseY(194) - 16, 12, 16));
        page.Strokes.Add(LineStroke(207, BaseY(207) - 32, 207, BaseY(207)));
        page.Strokes.Add(LineStroke(195, BaseY(195) - 42, 206, BaseY(206) - 52));
        // n
        page.Strokes.Add(LineStroke(222, BaseY(222) - 32, 222, BaseY(222)));
        page.Strokes.Add(LineStroke(222, BaseY(222) - 26, 246, BaseY(246)));
    }

    private static StrokeData LineStroke(double x1, double y1, double x2, double y2) => new()
    {
        ColorHex = "#FF1E40AF",
        Thickness = 3.8,
        PenType = PenType.Fountain,
        Points =
        {
            new InkPoint(x1, y1, 0.45f),
            new InkPoint((x1 + x2) * 0.5 + 1.4, (y1 + y2) * 0.5 - 1.2, 0.65f),
            new InkPoint(x2, y2, 0.50f)
        }
    };

    private static StrokeData LoopStroke(double cx, double cy, double rx, double ry)
    {
        var s = new StrokeData { ColorHex = "#FF1E40AF", Thickness = 3.8, PenType = PenType.Fountain };
        for (int i = 0; i <= 14; i++)
        {
            double a = i * 2 * Math.PI / 14;
            s.Points.Add(new InkPoint(cx + rx * Math.Cos(a), cy + ry * Math.Sin(a), 0.55f));
        }
        return s;
    }
}
