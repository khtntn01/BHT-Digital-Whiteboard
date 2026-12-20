using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using BHT.Core.Models;
using Svg;

namespace BHT.PdfAndMedia;

public static class MediaImportService
{
    public static ImageElement CreateImageElementFromFile(string filePath, double worldX, double worldY, double maxWidth = 640)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Không tìm thấy tệp hình ảnh.", filePath);

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        byte[] pngBytes;
        string? svgContent = null;

        if (ext == ".svg")
        {
            svgContent = File.ReadAllText(filePath);
            var svgDoc = SvgDocument.Open(filePath);
            double w = svgDoc.Width.Value > 0 ? svgDoc.Width.Value : 600;
            double h = svgDoc.Height.Value > 0 ? svgDoc.Height.Value : 400;
            if (w > 1600)
            {
                double scale = 1600 / w;
                w *= scale;
                h *= scale;
            }
            using var bmp = svgDoc.Draw((int)Math.Max(16, w), (int)Math.Max(16, h));
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            pngBytes = ms.ToArray();
        }
        else
        {
            // Normalize PNG/JPG/BMP to PNG bytes for self-contained .bhtwb serialization
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(filePath, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bi));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            pngBytes = ms.ToArray();
        }

        // Measure pixel dimensions
        var decoder = BitmapDecoder.Create(new MemoryStream(pngBytes), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        double imgW = frame.PixelWidth;
        double imgH = frame.PixelHeight;
        if (imgW > maxWidth && imgW > 0)
        {
            double ratio = maxWidth / imgW;
            imgW *= ratio;
            imgH *= ratio;
        }

        return new ImageElement
        {
            X = worldX,
            Y = worldY,
            Width = Math.Max(40, imgW),
            Height = Math.Max(40, imgH),
            SourcePath = filePath,
            Base64PngData = Convert.ToBase64String(pngBytes),
            SvgContent = svgContent
        };
    }

    public static TextElement CreateTextElement(
        string text,
        double worldX,
        double worldY,
        string colorHex = "#FF111827",
        double fontSize = 24,
        string fontFamily = "Segoe UI",
        bool bold = false,
        bool italic = false,
        bool underline = false,
        string alignment = "Left")
    {
        double approxWidth = Math.Clamp(text.Split('\n').Max(l => l.Length) * fontSize * 0.62 + 32, 160, 760);
        double approxHeight = Math.Max(48, text.Split('\n').Length * fontSize * 1.45 + 20);
        return new TextElement
        {
            X = worldX,
            Y = worldY,
            Width = approxWidth,
            Height = approxHeight,
            Text = text,
            FontFamily = fontFamily,
            FontSize = fontSize,
            ColorHex = colorHex,
            IsBold = bold,
            IsItalic = italic,
            IsUnderline = underline,
            Alignment = alignment
        };
    }

    public static MathElement CreateMathElement(string latex, double worldX, double worldY, string colorHex = "#FF111827", double fontSize = 32)
    {
        var size = ElementVisualRenderer.MeasureMath(latex, fontSize);
        return new MathElement
        {
            X = worldX,
            Y = worldY,
            Width = Math.Max(60, size.Width + 24),
            Height = Math.Max(40, size.Height + 16),
            Latex = latex,
            FontSize = fontSize,
            ColorHex = colorHex
        };
    }

    public static VideoElement CreateVideoElement(string filePath, double worldX, double worldY)
    {
        return new VideoElement
        {
            X = worldX,
            Y = worldY,
            Width = 480,
            Height = 290,
            SourcePath = filePath,
            Title = Path.GetFileName(filePath)
        };
    }
}
