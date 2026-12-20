using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace BHT.AI.Recognition;

public sealed record ImageAnalysisResult(
    string ExtractedText,
    string ShapeHint,
    bool OcrSucceeded);

/// <summary>
/// Reads pasted screenshots or photos of Math/Physics exercises using Windows 10/11 OCR
/// combined with lightweight 2D pixel geometry detection as a fallback when no text is found.
/// </summary>
public sealed class ImageProblemAnalyzer
{
    public async Task<ImageAnalysisResult> AnalyzeAsync(BitmapSource image)
    {
        string ocrText = string.Empty;
        bool ocrOk = false;

        try
        {
            ocrText = await RunWindowsOcrAsync(image);
            ocrOk = !string.IsNullOrWhiteSpace(ocrText);
        }
        catch
        {
            ocrOk = false;
        }

        string shapeHint = DetectGeometricShapeHint(image);
        return new ImageAnalysisResult(ocrText.Trim(), shapeHint, ocrOk);
    }

    private static async Task<string> RunWindowsOcrAsync(BitmapSource image)
    {
        // Convert WPF BitmapSource -> PNG stream -> SoftwareBitmap for Windows.Media.Ocr
        using var ms = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        encoder.Save(ms);
        ms.Position = 0;

        using var ras = new InMemoryRandomAccessStream();
        await ras.WriteAsync(ms.ToArray().AsBuffer());
        ras.Seek(0);

        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(ras);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

        OcrEngine? engine = OcrEngine.TryCreateFromLanguage(new Language("vi-VN"))
            ?? OcrEngine.TryCreateFromUserProfileLanguages()
            ?? OcrEngine.TryCreateFromLanguage(new Language("en-US"));

        if (engine == null) return string.Empty;

        var result = await engine.RecognizeAsync(softwareBitmap);
        return result?.Text ?? string.Empty;
    }

    /// <summary>
    /// Detects prominent dark-on-light (or light-on-dark) geometric structure from a diagram screenshot
    /// when OCR yields insufficient text.
    /// </summary>
    public static string DetectGeometricShapeHint(BitmapSource source)
    {
        try
        {
            var formatted = new FormatConvertedBitmap(source, PixelFormats.Gray8, null, 0);
            int targetW = Math.Clamp(formatted.PixelWidth, 24, 140);
            int targetH = Math.Clamp(formatted.PixelHeight, 24, 140);
            double sx = (double)targetW / formatted.PixelWidth;
            double sy = (double)targetH / formatted.PixelHeight;
            var scaled = new TransformedBitmap(formatted, new ScaleTransform(sx, sy));

            int w = scaled.PixelWidth;
            int h = scaled.PixelHeight;
            byte[] pixels = new byte[w * h];
            scaled.CopyPixels(pixels, w, 0);

            long sum = 0;
            foreach (byte b in pixels) sum += b;
            double mean = sum / (double)pixels.Length;
            bool darkBg = mean < 110;

            int fgCount = 0;
            int minX = w, maxX = -1, minY = h, maxY = -1;
            int topHalfFg = 0, bottomHalfFg = 0;
            int centerCrossFg = 0;

            for (int y = 2; y < h - 2; y++)
            {
                for (int x = 2; x < w - 2; x++)
                {
                    byte v = pixels[y * w + x];
                    bool isFg = darkBg ? v > mean + 35 : v < mean - 35;
                    if (!isFg) continue;

                    fgCount++;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                    if (y < h / 2) topHalfFg++; else bottomHalfFg++;
                    if (Math.Abs(x - w / 2) <= 2 || Math.Abs(y - h / 2) <= 2) centerCrossFg++;
                }
            }

            if (fgCount < 16 || maxX <= minX || maxY <= minY) return string.Empty;

            int bw = maxX - minX + 1;
            int bh = maxY - minY + 1;
            double aspect = bw / (double)bh;

            // Crosshair / coordinate axis heuristic
            if (centerCrossFg > fgCount * 0.42 && bw > w * 0.4 && bh > h * 0.4)
                return "Vẽ trục tọa độ Oxy";

            // Tapered top -> triangle or pyramid
            double topBottomRatio = topHalfFg / Math.Max(1.0, bottomHalfFg);
            if (topBottomRatio < 0.62)
                return "Vẽ tam giác";

            // Check corner ink density to distinguish Circle vs Rectangle/Square
            int cornersHit = 0;
            int patch = Math.Max(3, Math.Min(bw, bh) / 8);
            (int cx, int cy)[] corners =
            {
                (minX, minY), (maxX - patch, minY),
                (minX, maxY - patch), (maxX - patch, maxY - patch)
            };
            foreach (var (cx, cy) in corners)
            {
                bool hit = false;
                for (int py = cy; py <= cy + patch && py < h; py++)
                {
                    for (int px = cx; px <= cx + patch && px < w; px++)
                    {
                        byte v = pixels[py * w + px];
                        if (darkBg ? v > mean + 35 : v < mean - 35) { hit = true; break; }
                    }
                    if (hit) break;
                }
                if (hit) cornersHit++;
            }

            if (cornersHit <= 1 && aspect is >= 0.78 and <= 1.28)
                return "Vẽ hình tròn";
            if (cornersHit >= 3)
                return aspect is >= 0.85 and <= 1.18 ? "Vẽ hình vuông" : "Vẽ hình chữ nhật";

            return string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
