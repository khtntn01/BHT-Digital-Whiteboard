using System.Diagnostics;
using System.Windows;

namespace BHT.Whiteboard;

public partial class AboutCoffeeWindow : Window
{
    public AboutCoffeeWindow()
    {
        InitializeComponent();
        TxtAppVersionBadge.Text = $"Phiên bản v{GitHubUpdateService.CurrentVersion}";
    }

    private void BtnBack_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnCopyAccount_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText("8856390841");
        TxtCopyStatus.Text = "✅ Đã sao chép số tài khoản 8856390841 (BIDV)! Cảm ơn thầy/cô ♥";
    }

    private void BtnCopyNote_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(TxtTransferNote.Text);
        TxtCopyStatus.Text = "✅ Đã sao chép nội dung chuyển khoản! Cảm ơn thầy/cô ♥";
    }

    private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        BtnUpdateApp.IsEnabled = false;
        TxtUpdateInfo.Text = "Đang kiểm tra phiên bản mới từ GitHub...";
        try
        {
            var latest = await GitHubUpdateService.CheckForUpdateAsync();
            if (latest == null)
            {
                TxtUpdateInfo.Text = $"Không thể kết nối GitHub hoặc chưa có Release công khai (đang dùng v{GitHubUpdateService.CurrentVersion}).";
                MessageBox.Show(
                    $"Hiện chưa tìm thấy bản phát hành mới trên GitHub ({GitHubUpdateService.ReleasesWebUrl}).\nPhiên bản hiện tại: v{GitHubUpdateService.CurrentVersion}.",
                    "Kiểm tra cập nhật",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (!latest.IsNewerThanCurrent)
            {
                TxtUpdateInfo.Text = $"Bạn đang sử dụng phiên bản mới nhất ({latest.TagName}).";
                MessageBox.Show(
                    $"Phần mềm đang ở phiên bản mới nhất ({latest.TagName})!",
                    "Cập nhật phần mềm",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"Đã phát hiện phiên bản mới {latest.TagName} trên GitHub!\n\n{latest.ReleaseNotes}\n\nBạn có muốn tải xuống và cập nhật tự động ngay bây giờ không?",
                "Cập nhật BHT Digital Whiteboard",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
            {
                TxtUpdateInfo.Text = $"Có bản cập nhật mới {latest.TagName}. Nhấn Cập nhật phần mềm để cài đặt.";
                return;
            }

            if (!string.IsNullOrWhiteSpace(latest.SetupDownloadUrl))
            {
                var progress = new Progress<int>(pct =>
                {
                    TxtUpdateInfo.Text = $"Đang tải bộ cài đặt {latest.TagName}: {pct}%...";
                });
                string setupPath = await GitHubUpdateService.DownloadInstallerAsync(latest.SetupDownloadUrl, progress);
                TxtUpdateInfo.Text = "Tải xong! Đang chạy trình cập nhật...";
                GitHubUpdateService.LaunchUpdaterAndExit(setupPath);
            }
            else
            {
                Process.Start(new ProcessStartInfo(latest.HtmlUrl) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            TxtUpdateInfo.Text = $"Lỗi kiểm tra cập nhật: {ex.Message}";
        }
        finally
        {
            BtnUpdateApp.IsEnabled = true;
        }
    }

    private void BtnOpenReleaseFolder_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo(GitHubUpdateService.ReleasesWebUrl) { UseShellExecute = true });
    }
}
