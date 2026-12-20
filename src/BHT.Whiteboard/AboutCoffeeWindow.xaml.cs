using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using BHT.AI.Recognition;
using BHT.Settings;

namespace BHT.Whiteboard;

public partial class AboutCoffeeWindow : Window
{
    private readonly SettingsService? _settingsService;

    private static readonly string[] DefaultGoogleModels =
    [
        "gemini-4-carbon",
        "gemini-helium",
        "gemini-3.8-flash",
        "gemini-3.5-flash-lite"
    ];

    private static readonly string[] DefaultOpenAiModels =
    [
        "gpt-6.3-astra",
        "gpt-6.2-sol",
        "gpt-6.1-terra",
        "gpt-6-luna"
    ];

    public AboutCoffeeWindow(SettingsService? settingsService = null)
    {
        InitializeComponent();
        _settingsService = settingsService;
        TxtAppVersionBadge.Text = $"Phiên bản v{GitHubUpdateService.CurrentVersion}";
        LoadApiSettings();
    }

    private void LoadApiSettings()
    {
        foreach (var m in DefaultGoogleModels) CmbGoogleModel.Items.Add(m);
        foreach (var m in DefaultOpenAiModels) CmbOpenAiModel.Items.Add(m);

        var s = _settingsService?.Current;
        string provider = s?.AiProvider ?? "Auto";
        foreach (ComboBoxItem item in CmbAiProvider.Items)
        {
            if (string.Equals(item.Tag?.ToString(), provider, StringComparison.OrdinalIgnoreCase))
            {
                CmbAiProvider.SelectedItem = item;
                break;
            }
        }
        if (CmbAiProvider.SelectedIndex < 0) CmbAiProvider.SelectedIndex = 0;

        TxtGoogleApiKey.Text = s?.GoogleApiKey ?? "";
        CmbGoogleModel.Text = string.IsNullOrWhiteSpace(s?.GoogleModel) ? "gemini-3.8-flash" : s.GoogleModel;

        TxtOpenAiApiKey.Text = s?.OpenAiApiKey ?? "";
        CmbOpenAiModel.Text = string.IsNullOrWhiteSpace(s?.OpenAiModel) ? "gpt-6.2-sol" : s.OpenAiModel;
    }

    private void BtnSaveApiSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsService == null) return;
        var s = _settingsService.Current;
        s.AiProvider = (CmbAiProvider.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
        s.GoogleApiKey = TxtGoogleApiKey.Text.Trim();
        s.GoogleModel = string.IsNullOrWhiteSpace(CmbGoogleModel.Text) ? "gemini-3.8-flash" : CmbGoogleModel.Text.Trim();
        s.OpenAiApiKey = TxtOpenAiApiKey.Text.Trim();
        s.OpenAiModel = string.IsNullOrWhiteSpace(CmbOpenAiModel.Text) ? "gpt-6.2-sol" : CmbOpenAiModel.Text.Trim();
        _settingsService.Save();
        TxtApiStatus.Text = $"✅ Đã lưu cấu hình AI ({s.AiProvider}) • Gemini: {s.GoogleModel} | OpenAI: {s.OpenAiModel}";
    }

    private async void BtnFetchGoogleModels_Click(object sender, RoutedEventArgs e)
    {
        string key = TxtGoogleApiKey.Text.Trim();
        if (string.IsNullOrEmpty(key))
        {
            TxtApiStatus.Text = "⚠ Vui lòng dán Google Gemini API Key trước khi tải model.";
            return;
        }
        BtnFetchGoogleModels.IsEnabled = false;
        TxtApiStatus.Text = "Đang tải danh sách model mới nhất từ Google...";
        try
        {
            var models = await CloudAiDiagramClient.FetchLatestGoogleModelsAsync(key);
            if (models.Count > 0)
            {
                CmbGoogleModel.Items.Clear();
                foreach (var m in models) CmbGoogleModel.Items.Add(m);
                CmbGoogleModel.Text = models[0];
                TxtApiStatus.Text = $"✅ Đã tải {models.Count} model Gemini mới nhất (mặc định: {models[0]}). Nhớ nhấn Lưu cấu hình AI.";
            }
            else
            {
                TxtApiStatus.Text = "⚠ Không tải được danh sách model (kiểm tra API Key hoặc mạng).";
            }
        }
        finally
        {
            BtnFetchGoogleModels.IsEnabled = true;
        }
    }

    private async void BtnFetchOpenAiModels_Click(object sender, RoutedEventArgs e)
    {
        string key = TxtOpenAiApiKey.Text.Trim();
        if (string.IsNullOrEmpty(key))
        {
            TxtApiStatus.Text = "⚠ Vui lòng dán OpenAI API Key trước khi tải model.";
            return;
        }
        BtnFetchOpenAiModels.IsEnabled = false;
        TxtApiStatus.Text = "Đang tải danh sách model mới nhất từ OpenAI...";
        try
        {
            var models = await CloudAiDiagramClient.FetchLatestOpenAiModelsAsync(key);
            if (models.Count > 0)
            {
                CmbOpenAiModel.Items.Clear();
                foreach (var m in models) CmbOpenAiModel.Items.Add(m);
                CmbOpenAiModel.Text = models[0];
                TxtApiStatus.Text = $"✅ Đã tải {models.Count} model OpenAI mới nhất (mặc định: {models[0]}). Nhớ nhấn Lưu cấu hình AI.";
            }
            else
            {
                TxtApiStatus.Text = "⚠ Không tải được danh sách model (kiểm tra API Key hoặc mạng).";
            }
        }
        finally
        {
            BtnFetchOpenAiModels.IsEnabled = true;
        }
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
