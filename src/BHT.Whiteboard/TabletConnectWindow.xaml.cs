using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using BHT.InkEngine;
using BHT.Settings;

namespace BHT.Whiteboard;

public partial class TabletConnectWindow : Window
{
    private readonly TabletCompanionServer _server;
    private readonly WhiteboardInkSurface? _inkSurface;
    private readonly SettingsService? _settingsService;
    private bool _loadingSettings;
    private bool _isTestDrawing;
    private Point _lastTestPoint;

    public TabletConnectWindow(
        TabletCompanionServer server,
        WhiteboardInkSurface? inkSurface = null,
        SettingsService? settingsService = null)
    {
        InitializeComponent();
        _server = server;
        _inkSurface = inkSurface;
        _settingsService = settingsService;

        _server.ClientCountChanged += OnClientCountChanged;
        Closed += (_, _) => _server.ClientCountChanged -= OnClientCountChanged;

        LoadStylusSettings();
        EnsureStartedAndPopulate();
    }

    private void LoadStylusSettings()
    {
        _loadingSettings = true;
        try
        {
            ChkUsePressure.IsChecked = _inkSurface?.UsePressure ?? _settingsService?.Current.UsePressure ?? true;
            ChkUseTilt.IsChecked = _inkSurface?.UseTilt ?? _settingsService?.Current.UseTilt ?? true;
            ChkPalmRejection.IsChecked = _inkSurface?.PalmRejectionEnabled ?? _settingsService?.Current.PalmRejectionEnabled ?? true;
            ChkTouchDrawing.IsChecked = _inkSurface?.TouchDrawingEnabled ?? _settingsService?.Current.TouchDrawingEnabled ?? true;
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void StylusSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        bool p = ChkUsePressure.IsChecked == true;
        bool t = ChkUseTilt.IsChecked == true;
        bool palm = ChkPalmRejection.IsChecked == true;
        bool touch = ChkTouchDrawing.IsChecked == true;

        if (_inkSurface != null)
        {
            _inkSurface.UsePressure = p;
            _inkSurface.UseTilt = t;
            _inkSurface.PalmRejectionEnabled = palm;
            _inkSurface.TouchDrawingEnabled = touch;
        }
        if (_settingsService != null)
        {
            _settingsService.Current.UsePressure = p;
            _settingsService.Current.UseTilt = t;
            _settingsService.Current.PalmRejectionEnabled = palm;
            _settingsService.Current.TouchDrawingEnabled = touch;
            _settingsService.Save();
        }
    }

    #region Live Stylus Test Canvas (Screenless Pen Tablets: Wacom / XP-Pen / Huion)

    private void BtnClearTestPad_Click(object sender, RoutedEventArgs e)
    {
        StylusTestCanvas.Children.Clear();
        BarPressure.Value = 0;
        TxtStylusTelemetry.Text = "0% | Nghiêng: 0°, 0°";
    }

    private void TestCanvas_StylusDown(object sender, StylusDownEventArgs e)
    {
        _isTestDrawing = true;
        StylusTestCanvas.CaptureStylus();
        var pts = e.GetStylusPoints(StylusTestCanvas);
        if (pts.Count == 0) return;
        _lastTestPoint = pts[0].ToPoint();
        UpdateStylusReadout(pts[0], e.Inverted);
        e.Handled = true;
    }

    private void TestCanvas_StylusMove(object sender, StylusEventArgs e)
    {
        if (!_isTestDrawing) return;
        var pts = e.GetStylusPoints(StylusTestCanvas);
        if (pts.Count == 0) return;
        foreach (var sp in pts)
        {
            var cur = sp.ToPoint();
            double thick = ChkUsePressure.IsChecked == true ? Math.Max(1.2, sp.PressureFactor * 8.5) : 3.2;
            AddTestSegment(_lastTestPoint, cur, thick, e.Inverted ? Brushes.Crimson : Brushes.RoyalBlue);
            _lastTestPoint = cur;
            UpdateStylusReadout(sp, e.Inverted);
        }
        e.Handled = true;
    }

    private void TestCanvas_StylusUp(object sender, StylusEventArgs e)
    {
        _isTestDrawing = false;
        StylusTestCanvas.ReleaseStylusCapture();
        e.Handled = true;
    }

    private void UpdateStylusReadout(StylusPoint sp, bool inverted)
    {
        double pct = Math.Clamp(sp.PressureFactor * 100.0, 0, 100);
        int tx = sp.HasProperty(StylusPointProperties.XTiltOrientation) ? sp.GetPropertyValue(StylusPointProperties.XTiltOrientation) : 0;
        int ty = sp.HasProperty(StylusPointProperties.YTiltOrientation) ? sp.GetPropertyValue(StylusPointProperties.YTiltOrientation) : 0;

        BarPressure.Value = pct;
        TxtStylusTelemetry.Text = $"{pct:0}% | Nghiêng: {tx}°, {ty}°";
        TxtStylusStatus.Text = inverted
            ? "🟢 Đã nhận ĐẦU TẨY NGƯỢC của bút bảng vẽ!"
            : "🟢 Đã nhận bút cảm ứng bảng vẽ (Windows Ink hoạt động tốt)!";
        TxtStylusStatus.Foreground = new SolidColorBrush(Color.FromRgb(21, 128, 61));
    }

    private void TestCanvas_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.StylusDevice != null) return;
        _isTestDrawing = true;
        _lastTestPoint = e.GetPosition(StylusTestCanvas);
        StylusTestCanvas.CaptureMouse();
        TxtStylusStatus.Text = "ℹ Đang vẽ bằng Chuột (chưa phát hiện tín hiệu Stylus/bảng vẽ).";
        TxtStylusStatus.Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105));
    }

    private void TestCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isTestDrawing || e.StylusDevice != null) return;
        var cur = e.GetPosition(StylusTestCanvas);
        AddTestSegment(_lastTestPoint, cur, 2.8, Brushes.SlateGray);
        _lastTestPoint = cur;
    }

    private void TestCanvas_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.StylusDevice != null) return;
        _isTestDrawing = false;
        StylusTestCanvas.ReleaseMouseCapture();
    }

    private void AddTestSegment(Point a, Point b, double thickness, Brush brush)
    {
        StylusTestCanvas.Children.Add(new Line
        {
            X1 = a.X,
            Y1 = a.Y,
            X2 = b.X,
            Y2 = b.Y,
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
    }

    #endregion

    #region Wireless / USB Tablet Companion Controls

    private void EnsureStartedAndPopulate()
    {
        if (!_server.IsRunning)
        {
            try
            {
                _server.Start(5858);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể bật máy chủ kết nối máy tính bảng:\n{ex.Message}",
                    "Kết nối Bảng vẽ", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        PopulateAdapters();
        RefreshUi();
    }

    private void PopulateAdapters()
    {
        CmbLanIp.Items.Clear();
        foreach (var ep in UsbTabletBridge.GetPrioritizedEndpoints())
            CmbLanIp.Items.Add(ep);
        if (CmbLanIp.Items.Count > 0)
            CmbLanIp.SelectedIndex = 0;
    }

    private void RefreshUi()
    {
        if (!_server.IsRunning)
        {
            TxtStatusBadge.Text = "⚫ Đã tắt kết nối";
            BtnToggleServer.Content = "▶ Bật lại kết nối";
            TxtPin.Text = "----";
            TxtPairingUrl.Text = "Máy chủ đang tạm dừng.";
            ImgQr.Source = null;
            return;
        }

        BtnToggleServer.Content = "⏹ Ngắt máy chủ kết nối";
        TxtPin.Text = _server.Pin;
        UpdateClientBadge(_server.ConnectedClientCount);

        var ep = CmbLanIp.SelectedItem as TabletNetworkEndpoint;
        string ip = ep?.Ip ?? "127.0.0.1";
        bool wired = ep?.IsWired == true;
        string url = _server.BuildPairingUrl(ip, wired);
        TxtPairingUrl.Text = url;

        RenderQr(url);
    }

    private void RenderQr(string url)
    {
        try
        {
            byte[] pngBytes = TabletCompanionServer.GenerateQrPngBytes(url, 10);
            using var ms = new MemoryStream(pngBytes);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            ImgQr.Source = bmp;
        }
        catch { }
    }

    private void UpdateClientBadge(int count)
    {
        TxtStatusBadge.Text = count > 0
            ? $"🟢 Đã kết nối {count} máy tính bảng"
            : "🟡 Đang chờ kết nối...";
    }

    private void OnClientCountChanged(int count)
    {
        Dispatcher.BeginInvoke(() => UpdateClientBadge(count));
    }

    private void CmbLanIp_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshUi();
    }

    private void BtnRefreshAdapters_Click(object sender, RoutedEventArgs e)
    {
        PopulateAdapters();
        RefreshUi();
        TxtCopyInfo.Text = "↻ Đã quét lại danh sách cổng USB / mạng LAN / Wi‑Fi.";
    }

    private async void BtnUsbConnect_Click(object sender, RoutedEventArgs e)
    {
        if (!_server.IsRunning)
        {
            _server.Start(5858);
            RefreshUi();
        }

        BtnUsbConnect.IsEnabled = false;
        TxtUsbStatus.Text = "⏳ Đang kiểm tra cáp USB và thiết lập đường truyền adb reverse...";
        try
        {
            var res = await UsbTabletBridge.SetupAndroidUsbReverseAsync(_server.Port, _server.Pin, autoOpenBrowser: true);
            TxtUsbStatus.Text = res.Message;

            if (res.Success && !string.IsNullOrEmpty(res.WiredUrl))
            {
                TxtPairingUrl.Text = res.WiredUrl;
                RenderQr(res.WiredUrl);
                TxtCopyInfo.Text = "⚡ Đường truyền cáp USB đã sẵn sàng (độ trễ siêu thấp).";
            }
            else if (res.MissingAdb)
            {
                var open = MessageBox.Show(
                    res.Message + "\n\nBạn có muốn mở trang tải Google Android Platform-Tools (chứa adb.exe) ngay bây giờ không?",
                    "Kết nối USB Có dây (ADB)",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);
                if (open == MessageBoxResult.Yes)
                {
                    Process.Start(new ProcessStartInfo(UsbTabletBridge.AndroidPlatformToolsUrl) { UseShellExecute = true });
                }
            }
        }
        finally
        {
            BtnUsbConnect.IsEnabled = true;
        }
    }

    private void BtnCopyUrl_Click(object sender, RoutedEventArgs e)
    {
        if (!_server.IsRunning) return;
        Clipboard.SetText(TxtPairingUrl.Text);
        TxtCopyInfo.Text = "✅ Đã sao chép đường dẫn! Dán vào trình duyệt Safari / Chrome trên máy tính bảng.";
    }

    private void BtnSyncNow_Click(object sender, RoutedEventArgs e)
    {
        if (_server.SnapshotProvider != null)
        {
            var snap = _server.SnapshotProvider();
            _server.BroadcastFrame(snap);
        }
        else
        {
            _server.BroadcastSync();
        }
        TxtCopyInfo.Text = "🔄 Đã gửi hình ảnh bảng trực tiếp tới máy tính bảng.";
    }

    private async void BtnToggleServer_Click(object sender, RoutedEventArgs e)
    {
        if (_server.IsRunning)
        {
            int oldPort = _server.Port;
            _server.Stop();
            await UsbTabletBridge.RemoveAndroidUsbReverseAsync(oldPort);
        }
        else
        {
            _server.Start(5858);
        }
        RefreshUi();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

    #endregion
}
