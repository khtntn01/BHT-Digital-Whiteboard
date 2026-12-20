using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BHT.Core.Models;
using BHT.InkEngine;
using WpfMath.Parsers;
using WpfMath.Rendering;
using XamlMath;

namespace BHT.PdfAndMedia;

public static class ElementVisualRenderer
{
    private static readonly Dictionary<string, BitmapImage> BitmapCache = new();

    public static void RenderElement(DrawingContext dc, BoardElement element)
    {
        bool rotated = Math.Abs(element.RotationDegrees) > 0.01;
        if (rotated)
        {
            dc.PushTransform(new RotateTransform(
                element.RotationDegrees,
                element.X + element.Width * 0.5,
                element.Y + element.Height * 0.5));
        }

        switch (element)
        {
            case ImageElement img:
                RenderImage(dc, img);
                break;
            case PdfPageElement pdf:
                RenderPdfPage(dc, pdf);
                break;
            case TextElement txt:
                RenderText(dc, txt);
                break;
            case MathElement math:
                RenderMath(dc, math);
                break;
            case VideoElement vid:
                RenderVideoCard(dc, vid);
                break;
            case MaskCurtainElement mask:
                RenderMaskCurtain(dc, mask);
                break;
        }

        if (rotated) dc.Pop();
    }

    private static void RenderImage(DrawingContext dc, ImageElement img)
    {
        var bmp = GetCachedBitmap(img.Id.ToString(), img.Base64PngData, img.SourcePath);
        if (bmp == null) return;
        if (img.Opacity < 0.99) dc.PushOpacity(img.Opacity);
        dc.DrawImage(bmp, new Rect(img.X, img.Y, img.Width, img.Height));
        if (img.Opacity < 0.99) dc.Pop();
    }

    private static void RenderPdfPage(DrawingContext dc, PdfPageElement pdf)
    {
        var rect = new Rect(pdf.X, pdf.Y, pdf.Width, pdf.Height);
        var borderPen = new Pen(new SolidColorBrush(Color.FromRgb(203, 213, 225)), 1.5);
        borderPen.Freeze();
        dc.DrawRectangle(Brushes.White, borderPen, rect);

        var bmp = GetCachedBitmap("pdf_" + pdf.Id, pdf.CachedPagePngBase64, null);
        if (bmp != null)
        {
            dc.DrawImage(bmp, rect);
        }

        // Subtle page badge in top-right corner
        var badgeBrush = new SolidColorBrush(Color.FromArgb(200, 30, 41, 59));
        badgeBrush.Freeze();
        dc.DrawRoundedRectangle(badgeBrush, null, new Rect(pdf.X + pdf.Width - 78, pdf.Y + 8, 68, 22), 4, 4);
        var ft = new FormattedText($"PDF tr.{pdf.PageNumber}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 11, Brushes.White, 1.0);
        dc.DrawText(ft, new Point(pdf.X + pdf.Width - 70, pdf.Y + 11));
    }

    private static void RenderText(DrawingContext dc, TextElement txt)
    {
        var rect = new Rect(txt.X, txt.Y, txt.Width, txt.Height);
        var bg = StrokeGeometryBuilder.CreateFrozenBrush(txt.BackgroundHex, 1.0);
        if (bg.Color.A > 0)
            dc.DrawRoundedRectangle(bg, null, rect, 6, 6);

        var fg = StrokeGeometryBuilder.CreateFrozenBrush(txt.ColorHex, 1.0);
        var tf = new Typeface(
            new FontFamily(txt.FontFamily),
            txt.IsItalic ? FontStyles.Italic : FontStyles.Normal,
            txt.IsBold ? FontWeights.Bold : FontWeights.Normal,
            FontStretches.Normal);

        var ft = new FormattedText(
            txt.Text ?? string.Empty,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            tf,
            Math.Max(8, txt.FontSize),
            fg,
            1.0)
        {
            MaxTextWidth = Math.Max(4, txt.Width - 4),
            TextAlignment = txt.Alignment switch
            {
                "Center" => TextAlignment.Center,
                "Right" => TextAlignment.Right,
                _ => TextAlignment.Left
            }
        };

        if (txt.IsUnderline)
            ft.SetTextDecorations(TextDecorations.Underline);

        double drawY = string.Equals(txt.Alignment, "Center", StringComparison.OrdinalIgnoreCase)
            ? txt.Y + Math.Max(0, (txt.Height - ft.Height) * 0.5)
            : txt.Y + 6;
        dc.DrawText(ft, new Point(txt.X + 2, drawY));
    }

    public static Size MeasureMath(string latex, double fontSize)
    {
        try
        {
            var formula = WpfTeXFormulaParser.Instance.Parse(latex);
            var env = WpfTeXEnvironment.Create(TexStyle.Display, fontSize, "Arial");
            var geo = formula.RenderToGeometry(env);
            if (!geo.Bounds.IsEmpty)
                return new Size(geo.Bounds.Width, geo.Bounds.Height);
        }
        catch { }
        return new Size(Math.Max(80, latex.Length * fontSize * 0.55), fontSize * 1.6);
    }

    private static void RenderMath(DrawingContext dc, MathElement math)
    {
        try
        {
            var formula = WpfTeXFormulaParser.Instance.Parse(math.Latex);
            var fg = StrokeGeometryBuilder.CreateFrozenBrush(math.ColorHex, 1.0);
            var env = WpfTeXEnvironment.Create(TexStyle.Display, math.FontSize, "Arial");
            var geo = formula.RenderToGeometry(env, x: math.X + 8, y: math.Y + 8);
            dc.DrawGeometry(fg, null, geo);
        }
        catch
        {
            // Graceful fallback if LaTeX has syntax error while user edits
            var ft = new FormattedText(math.Latex, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Cambria Math"), math.FontSize,
                StrokeGeometryBuilder.CreateFrozenBrush(math.ColorHex, 1.0), 1.0);
            dc.DrawText(ft, new Point(math.X + 8, math.Y + 8));
        }
    }

    private static void RenderVideoCard(DrawingContext dc, VideoElement vid)
    {
        var rect = new Rect(vid.X, vid.Y, vid.Width, vid.Height);
        var bg = new SolidColorBrush(Color.FromRgb(15, 23, 42));
        bg.Freeze();
        var border = new Pen(new SolidColorBrush(Color.FromRgb(59, 130, 246)), 2.0);
        border.Freeze();
        dc.DrawRoundedRectangle(bg, border, rect, 10, 10);

        double cx = vid.X + vid.Width * 0.5;
        double cy = vid.Y + vid.Height * 0.46;
        var circleBg = new SolidColorBrush(Color.FromArgb(220, 37, 99, 235));
        circleBg.Freeze();
        dc.DrawEllipse(circleBg, null, new Point(cx, cy), 32, 32);

        var tri = new StreamGeometry();
        using (var ctx = tri.Open())
        {
            ctx.BeginFigure(new Point(cx - 9, cy - 14), true, true);
            ctx.LineTo(new Point(cx + 16, cy), true, true);
            ctx.LineTo(new Point(cx - 9, cy + 14), true, true);
        }
        tri.Freeze();
        dc.DrawGeometry(Brushes.White, null, tri);

        var ft = new FormattedText($"🎬 {vid.Title} (Nhấp đúp để phát)",
            CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 14, Brushes.White, 1.0)
        {
            MaxTextWidth = Math.Max(60, vid.Width - 24),
            TextAlignment = TextAlignment.Center
        };
        dc.DrawText(ft, new Point(vid.X + 12, vid.Y + vid.Height - 40));
    }

    private static void RenderMaskCurtain(DrawingContext dc, MaskCurtainElement mask)
    {
        if (mask.IsRevealed) return;
        var rect = new Rect(mask.X, mask.Y, mask.Width, mask.Height);
        var cover = StrokeGeometryBuilder.CreateFrozenBrush(mask.CoverColorHex, 0.96);
        var border = new Pen(Brushes.Gold, 2.0) { DashStyle = DashStyles.Dash };
        border.Freeze();
        dc.DrawRoundedRectangle(cover, border, rect, 8, 8);

        var ft = new FormattedText($"🔒 {mask.Label}",
            CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 16, Brushes.White, 1.0)
        {
            MaxTextWidth = Math.Max(40, mask.Width - 16),
            TextAlignment = TextAlignment.Center
        };
        dc.DrawText(ft, new Point(mask.X + 8, mask.Y + mask.Height * 0.5 - 12));
    }

    private static BitmapImage? GetCachedBitmap(string cacheKey, string? base64, string? filePath)
    {
        if (BitmapCache.TryGetValue(cacheKey, out var cached)) return cached;
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            if (!string.IsNullOrEmpty(base64))
            {
                bi.StreamSource = new MemoryStream(Convert.FromBase64String(base64));
            }
            else if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                bi.UriSource = new Uri(filePath, UriKind.Absolute);
            }
            else return null;

            bi.EndInit();
            bi.Freeze();
            BitmapCache[cacheKey] = bi;
            return bi;
        }
        catch
        {
            return null;
        }
    }
}
