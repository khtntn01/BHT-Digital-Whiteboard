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

        CmbLanIp.Items.Clear();
        foreach (var ip in TabletCompanionServer.GetLocalLanIPv4Addresses())
            CmbLanIp.Items.Add(ip);
        if (CmbLanIp.Items.Count > 0)
            CmbLanIp.SelectedIndex = 0;

        RefreshUi();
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

        string ip = CmbLanIp.SelectedItem?.ToString() ?? "127.0.0.1";
        string url = _server.BuildPairingUrl(ip);
        TxtPairingUrl.Text = url;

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

    private void BtnToggleServer_Click(object sender, RoutedEventArgs e)
    {
        if (_server.IsRunning)
            _server.Stop();
        else
            _server.Start(5858);
        RefreshUi();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
