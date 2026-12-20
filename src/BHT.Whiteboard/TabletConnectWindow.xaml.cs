using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace BHT.Whiteboard;

public partial class TabletConnectWindow : Window
{
    private readonly TabletCompanionServer _server;

    public TabletConnectWindow(TabletCompanionServer server)
    {
        InitializeComponent();
        _server = server;

        _server.ClientCountChanged += OnClientCountChanged;
        Closed += (_, _) => _server.ClientCountChanged -= OnClientCountChanged;

        EnsureStartedAndPopulate();
    }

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
                    "Kết nối Máy tính bảng", MessageBoxButton.OK, MessageBoxImage.Warning);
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
        _server.BroadcastSync();
        TxtCopyInfo.Text = "🔄 Đã gửi tín hiệu đồng bộ màn hình tới máy tính bảng.";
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
}
