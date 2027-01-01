using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BHT.AI.Handwriting;
using BHT.Core.Models;
using BHT.InkEngine;

namespace BHT.Whiteboard;

public partial class BeautifierPreviewWindow : Window
{
    private readonly HandwritingBeautifierService _service = new();
    private readonly List<StrokeData> _sourceStrokes;
    private readonly Func<IReadOnlyList<StrokeData>, Task<(string? Text, string EngineName)>>? _cloudOcr;
    private bool _isInitializing = true;

    public BeautifyResult? CurrentResult { get; private set; }
    public bool RevertRequested { get; private set; }

    public string EditedRecognizedText => TxtRecognizedOutput.Text;
    public string SelectedOutputFontFamily => CmbOutputFont?.SelectedItem?.ToString() ?? "Segoe UI";
    public double SelectedOutputFontSize => double.TryParse((CmbFontSize?.SelectedItem as ComboBoxItem)?.Content?.ToString(), CultureInfo.InvariantCulture, out double v) ? v : 26;
    public double SelectedLineSpacing => double.TryParse((CmbLineSpacing?.SelectedItem as ComboBoxItem)?.Content?.ToString(), CultureInfo.InvariantCulture, out double v) ? v : 1.45;
    public bool SelectedBold => BtnBold?.IsChecked == true;
    public bool SelectedItalic => BtnItalic?.IsChecked == true;
    public string SelectedAlignment => (CmbAlign?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Left";

    public BeautifierPreviewWindow(
        IReadOnlyList<StrokeData> targetStrokes,
        BeautifyMode defaultMode = BeautifyMode.HandwritingToText,
        double defaultIntensity = 0.85,
        string defaultFontFamily = "Segoe UI",
        double defaultFontSize = 26,
        Func<IReadOnlyList<StrokeData>, Task<(string? Text, string EngineName)>>? cloudOcr = null)
    {
        InitializeComponent();
        _sourceStrokes = targetStrokes.Select(s => s.Clone()).ToList();
        _cloudOcr = cloudOcr;

        PopulateFontFamilies(defaultFontFamily);
        SelectFontSize(defaultFontSize);

        SldIntensity.Value = Math.Clamp(defaultIntensity * 100.0, 10, 100);
        TxtIntensity.Text = $"{Math.Round(SldIntensity.Value)}%";

        foreach (ComboBoxItem item in CmbMode.Items)
        {
            if (item.Tag?.ToString() == defaultMode.ToString())
            {
                CmbMode.SelectedItem = item;
                break;
            }
        }
        if (CmbMode.SelectedIndex < 0) CmbMode.SelectedIndex = 0;

        _isInitializing = false;
        _ = UpdatePreviewAsync();
    }

    private void PopulateFontFamilies(string defaultFont)
    {
        string[] preferred =
        {
            "Segoe UI", "Times New Roman", "Arial", "Tahoma",
            "Cambria", "Calibri", "Consolas", "Segoe Print", "Segoe Script"
        };
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in preferred)
        {
            CmbOutputFont.Items.Add(p);
            added.Add(p);
        }
        foreach (var ff in Fonts.SystemFontFamilies.OrderBy(f => f.Source))
        {
            if (added.Add(ff.Source))
                CmbOutputFont.Items.Add(ff.Source);
        }

        int idx = -1;
        for (int i = 0; i < CmbOutputFont.Items.Count; i++)
        {
            if (string.Equals(CmbOutputFont.Items[i]?.ToString(), defaultFont, StringComparison.OrdinalIgnoreCase))
            {
                idx = i;
                break;
            }
        }
        CmbOutputFont.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void SelectFontSize(double size)
    {
        foreach (ComboBoxItem item in CmbFontSize.Items)
        {
            if (double.TryParse(item.Content?.ToString(), CultureInfo.InvariantCulture, out double v) && Math.Abs(v - size) < 1.5)
            {
                CmbFontSize.SelectedItem = item;
                return;
            }
        }
    }

    private async Task UpdatePreviewAsync()
    {
        if (_isInitializing || _sourceStrokes.Count == 0) return;

        var mode = GetSelectedMode();
        double intensity = SldIntensity.Value / 100.0;

        CurrentResult = await _service.BeautifyAsync(_sourceStrokes, mode, intensity, _cloudOcr);

        var origForRender = CurrentResult.OriginalStrokes
            .Select(s =>
            {
                var c = s.Clone();
                if (c.OriginalPoints != null && c.OriginalPoints.Count > 0)
                    c.Points = new List<InkPoint>(c.OriginalPoints);
                return c;
            }).ToList();

        WorldRect union = WorldRect.Empty;
        foreach (var s in origForRender) union = WorldRect.Union(union, s.Bounds);
        foreach (var s in CurrentResult.BeautifiedStrokes) union = WorldRect.Union(union, s.Bounds);
        if (union.IsEmpty) return;

        ImgBefore.Source = RenderStrokesToPreviewBitmap(origForRender, union, null);

        if (mode == BeautifyMode.HandwritingToText)
        {
            ImgAfter.Visibility = Visibility.Collapsed;
            TxtRecognizedOutput.Visibility = Visibility.Visible;
            PanelOutputFont.Visibility = Visibility.Visible;
            PanelVectorControls.Visibility = Visibility.Collapsed;
            TxtAfterLabel.Text = "SAU (Chữ đánh máy ngay ngắn thẳng hàng — có thể chỉnh sửa trước khi áp dụng)";

            ApplyTypedPreviewStyle();
            TxtRecognizedOutput.Text = string.IsNullOrWhiteSpace(CurrentResult.RecognizedText)
                ? "(Chưa nhận diện được chữ — bạn có thể gõ chỉnh trực tiếp vào đây)"
                : CurrentResult.RecognizedText;
        }
        else
        {
            ImgAfter.Visibility = Visibility.Visible;
            TxtRecognizedOutput.Visibility = Visibility.Collapsed;
            PanelOutputFont.Visibility = Visibility.Collapsed;
            PanelVectorControls.Visibility = Visibility.Visible;
            TxtAfterLabel.Text = "SAU (Nét chữ vector làm đẹp)";

            var ghost = ChkOverlayOriginal.IsChecked == true ? origForRender : null;
            ImgAfter.Source = RenderStrokesToPreviewBitmap(CurrentResult.BeautifiedStrokes, union, ghost);
        }

        var mb = CurrentResult.MetricsBefore;
        var ma = CurrentResult.MetricsAfter;
        TxtMetrics.Text = mode == BeautifyMode.HandwritingToText
            ? $"AI ({CurrentResult.EngineInfo}) đã đọc {mb.LineCount} hàng chữ ({mb.WordCount} từ) → Font '{SelectedOutputFontFamily}'"
            : $"Phân tích: {mb.LineCount} dòng • {mb.WordCount} từ • Độ nghiêng dòng: {mb.BaselineTiltDegrees:0.0}° → {ma.BaselineTiltDegrees:0.0}°";
    }

    private void ApplyTypedPreviewStyle()
    {
        if (TxtRecognizedOutput == null) return;
        TxtRecognizedOutput.FontFamily = new FontFamily(SelectedOutputFontFamily);
        TxtRecognizedOutput.FontSize = Math.Clamp(SelectedOutputFontSize * 0.85, 14, 34);
        TxtRecognizedOutput.FontWeight = SelectedBold ? FontWeights.Bold : FontWeights.Normal;
        TxtRecognizedOutput.FontStyle = SelectedItalic ? FontStyles.Italic : FontStyles.Normal;
        TxtRecognizedOutput.TextAlignment = SelectedAlignment switch
        {
            "Center" => TextAlignment.Center,
            "Right" => TextAlignment.Right,
            _ => TextAlignment.Left
        };
        if (_sourceStrokes.Count > 0)
        {
            TxtRecognizedOutput.Foreground = StrokeGeometryBuilder.CreateFrozenBrush(_sourceStrokes[0].ColorHex, 1.0);
        }
    }

    private BeautifyMode GetSelectedMode()
    {
        if (CmbMode.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<BeautifyMode>(item.Tag?.ToString(), out var mode))
            return mode;
        return BeautifyMode.HandwritingToText;
    }

    public static BitmapSource RenderStrokesToPreviewBitmap(
        IReadOnlyList<StrokeData> strokes,
        WorldRect bounds,
        IReadOnlyList<StrokeData>? ghostOriginal,
        double minThickness = 0.0,
        bool forceDarkInk = false)
    {
        double pad = 28;
        double w = Math.Max(120, bounds.Width + pad * 2);
        double h = Math.Max(80, bounds.Height + pad * 2);
        double scale = Math.Min(900.0 / w, 520.0 / h);
        scale = Math.Clamp(scale, 0.5, 2.5);

        int pxW = Math.Max(100, (int)Math.Ceiling(w * scale));
        int pxH = Math.Max(80, (int)Math.Ceiling(h * scale));

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, pxW, pxH));
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.PushTransform(new TranslateTransform(-bounds.X + pad, -bounds.Y + pad));

            if (ghostOriginal != null)
            {
                dc.PushOpacity(0.18);
                foreach (var g in ghostOriginal)
                    StrokeGeometryBuilder.DrawStroke(dc, g);
                dc.Pop();
            }

            foreach (var s in strokes)
            {
                if (minThickness > 0 || forceDarkInk)
                {
                    var boosted = s.Clone();
                    boosted.Thickness = Math.Max(boosted.Thickness, minThickness);
                    boosted.Opacity = 1.0;
                    if (forceDarkInk)
                        boosted.ColorHex = "#FF0F172A";
                    StrokeGeometryBuilder.DrawStroke(dc, boosted);
                }
                else
                {
                    StrokeGeometryBuilder.DrawStroke(dc, s);
                }
            }

            dc.Pop();
            dc.Pop();
        }

        var rtb = new RenderTargetBitmap(pxW, pxH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private void CmbMode_SelectionChanged(object sender, SelectionChangedEventArgs e) => _ = UpdatePreviewAsync();
    private void TypedStyle_Changed(object sender, SelectionChangedEventArgs e) => ApplyTypedPreviewStyle();
    private void TypedStyle_Click(object sender, RoutedEventArgs e) => ApplyTypedPreviewStyle();

    private void SldIntensity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtIntensity == null) return;
        TxtIntensity.Text = $"{Math.Round(e.NewValue)}%";
        _ = UpdatePreviewAsync();
    }

    private void ChkOverlay_Changed(object sender, RoutedEventArgs e) => _ = UpdatePreviewAsync();

    private void BtnRevert_Click(object sender, RoutedEventArgs e)
    {
        RevertRequested = true;
        DialogResult = true;
        Close();
    }

    private void BtnAccept_Click(object sender, RoutedEventArgs e)
    {
        RevertRequested = false;
        DialogResult = true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
