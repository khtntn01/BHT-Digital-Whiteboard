using System.Diagnostics;
using System.IO;
using System.Windows;

namespace BHT.Whiteboard;

public partial class AboutCoffeeWindow : Window
{
    public AboutCoffeeWindow()
    {
        InitializeComponent();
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

    private void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        string? repoUrl = TryGetGitHubOriginWebUrl();
        if (!string.IsNullOrEmpty(repoUrl))
        {
            Process.Start(new ProcessStartInfo($"{repoUrl}/releases") { UseShellExecute = true });
            TxtUpdateInfo.Text = $"Đã mở trang GitHub Releases ({repoUrl}/releases) để kiểm tra bản cập nhật mới.";
        }
        else
        {
            MessageBox.Show(
                "Phiên bản hiện tại: v1.1.0 (2026-12-20).\n\nKho GitHub cập nhật trực tuyến chưa được gắn địa chỉ remote 'origin'. Sau khi gắn remote GitHub cho dự án, nút này sẽ mở thẳng trang GitHub Releases để tải bản mới.",
                "Kiểm tra cập nhật phần mềm",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void BtnOpenReleaseFolder_Click(object sender, RoutedEventArgs e)
    {
        string? repoUrl = TryGetGitHubOriginWebUrl();
        if (!string.IsNullOrEmpty(repoUrl))
        {
            Process.Start(new ProcessStartInfo(repoUrl) { UseShellExecute = true });
            return;
        }

        string appDir = AppContext.BaseDirectory;
        if (Directory.Exists(appDir))
            Process.Start(new ProcessStartInfo("explorer.exe", appDir) { UseShellExecute = true });
    }

    private static string? TryGetGitHubOriginWebUrl()
    {
        try
        {
            var psi = new ProcessStartInfo("git", "remote get-url origin")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = AppContext.BaseDirectory
            };
            using var p = Process.Start(psi);
            if (p == null) return null;
            string raw = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(1500);
            if (p.ExitCode != 0 || string.IsNullOrWhiteSpace(raw)) return null;
            if (raw.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                raw = raw[..^4];
            if (raw.StartsWith("git@github.com:", StringComparison.OrdinalIgnoreCase))
                raw = "https://github.com/" + raw["git@github.com:".Length..];
            return raw.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? raw : null;
        }
        catch
        {
            return null;
        }
    }
}
