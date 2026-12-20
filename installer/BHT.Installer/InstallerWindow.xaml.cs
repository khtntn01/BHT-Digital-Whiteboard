using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;

namespace BHT.Installer;

public partial class InstallerWindow : Window
{
    private readonly bool _isUninstall;
    private const string AppDisplayName = "BHT Digital Whiteboard";
    private const string ExeName = "BHTDigitalWhiteboard.exe";
    private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BHTDigitalWhiteboard";

    public InstallerWindow(bool isUninstall)
    {
        InitializeComponent();
        _isUninstall = isUninstall;

        string defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "BHT Digital Whiteboard");
        TxtInstallDir.Text = defaultDir;

        if (_isUninstall)
        {
            TxtBannerTitle.Text = "GỠ CÀI ĐẶT BHT DIGITAL WHITEBOARD";
            TxtBannerSub.Text = "Xóa ứng dụng và các lối tắt khỏi hệ thống";
            ChkDesktop.Visibility = Visibility.Collapsed;
            ChkStartMenu.Visibility = Visibility.Collapsed;
            ChkFileAssoc.Visibility = Visibility.Collapsed;
            ChkLaunchAfter.Visibility = Visibility.Collapsed;
            BtnAction.Content = "Gỡ cài đặt";
            TxtStatus.Text = "Nhấn 'Gỡ cài đặt' để xóa BHT Digital Whiteboard khỏi máy tính.";
        }
    }

    public void SetInstallDir(string dir) => TxtInstallDir.Text = dir;

    public async Task<int> RunSilentInstallAsync()
    {
        try
        {
            ChkLaunchAfter.IsChecked = false;
            await RunInstallCoreAsync(showMessageBox: false);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    public async Task<int> RunSilentUninstallAsync()
    {
        try
        {
            await RunUninstallCoreAsync(showMessageBox: false);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private void BtnBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Chọn thư mục cài đặt BHT Digital Whiteboard",
            InitialDirectory = TxtInstallDir.Text
        };
        if (dlg.ShowDialog() == true)
            TxtInstallDir.Text = dlg.FolderName;
    }

    private async void BtnAction_Click(object sender, RoutedEventArgs e)
    {
        BtnAction.IsEnabled = false;
        BtnClose.IsEnabled = false;
        try
        {
            if (_isUninstall)
                await RunUninstallCoreAsync(showMessageBox: true);
            else
                await RunInstallCoreAsync(showMessageBox: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Đã xảy ra lỗi: {ex.Message}", AppDisplayName, MessageBoxButton.OK, MessageBoxImage.Error);
            TxtStatus.Text = $"Lỗi: {ex.Message}";
            BtnAction.IsEnabled = true;
        }
        finally
        {
            BtnClose.IsEnabled = true;
        }
    }

    private async Task RunInstallCoreAsync(bool showMessageBox)
    {
        string targetDir = TxtInstallDir.Text.Trim();
        if (string.IsNullOrWhiteSpace(targetDir))
            throw new InvalidOperationException("Thư mục cài đặt không hợp lệ.");

        bool createDesktop = ChkDesktop.IsChecked == true;
        bool createStartMenu = ChkStartMenu.IsChecked == true;
        bool associateFile = ChkFileAssoc.IsChecked == true;
        bool launchAfter = ChkLaunchAfter.IsChecked == true;

        TxtStatus.Text = "Đang chuẩn bị thư mục cài đặt...";
        PrgInstall.Value = 10;

        await Task.Run(() =>
        {
            Directory.CreateDirectory(targetDir);

            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BHT.Installer.payload.zip")
                ?? throw new FileNotFoundException("Không tìm thấy gói dữ liệu cài đặt nhúng.");

            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            int total = Math.Max(1, archive.Entries.Count);
            int count = 0;

            foreach (var entry in archive.Entries)
            {
                string destPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                if (!destPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                    continue;

                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(destPath);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                    entry.ExtractToFile(destPath, overwrite: true);
                }

                count++;
                if (count % 5 == 0 || count == total)
                {
                    int pct = 15 + (int)(count * 70.0 / total);
                    Dispatcher.Invoke(() =>
                    {
                        PrgInstall.Value = pct;
                        TxtStatus.Text = $"Đang giải nén tệp ({count}/{total})...";
                    });
                }
            }

            // Copy setup executable as Uninstall.exe inside install folder
            string? currentExe = Environment.ProcessPath;
            string uninstallExe = Path.Combine(targetDir, "Uninstall.exe");
            if (!string.IsNullOrEmpty(currentExe) && File.Exists(currentExe))
                File.Copy(currentExe, uninstallExe, overwrite: true);

            string appExe = Path.Combine(targetDir, ExeName);

            if (createDesktop)
            {
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    $"{AppDisplayName}.lnk");
                CreateShortcut(desktopLnk, appExe, targetDir, "BHT Digital Whiteboard");
            }

            if (createStartMenu)
            {
                string startDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    AppDisplayName);
                Directory.CreateDirectory(startDir);
                CreateShortcut(Path.Combine(startDir, $"{AppDisplayName}.lnk"), appExe, targetDir, "BHT Digital Whiteboard");
                CreateShortcut(Path.Combine(startDir, "Uninstall BHT Digital Whiteboard.lnk"), uninstallExe, targetDir, "Uninstall BHT Digital Whiteboard", "--uninstall");
            }

            if (associateFile)
            {
                RegisterFileAssociation(appExe);
            }

            RegisterAddRemovePrograms(targetDir, appExe, uninstallExe);
        });

        PrgInstall.Value = 100;
        TxtStatus.Text = "Cài đặt hoàn tất!";

        if (launchAfter && showMessageBox)
        {
            string appExe = Path.Combine(targetDir, ExeName);
            if (File.Exists(appExe))
            {
                Process.Start(new ProcessStartInfo(appExe) { UseShellExecute = true, WorkingDirectory = targetDir });
            }
            Close();
        }
        else if (showMessageBox)
        {
            MessageBox.Show("Đã cài đặt thành công BHT Digital Whiteboard!", AppDisplayName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private async Task RunUninstallCoreAsync(bool showMessageBox)
    {
        TxtStatus.Text = "Đang gỡ bỏ lối tắt và khóa đăng ký...";
        PrgInstall.Value = 40;

        await Task.Run(() =>
        {
            string desktopLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                $"{AppDisplayName}.lnk");
            if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

            string startDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                AppDisplayName);
            if (Directory.Exists(startDir)) Directory.Delete(startDir, true);

            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\.bhtwb", throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\BHTDigitalWhiteboard.Project", throwOnMissingSubKey: false);
        });

        PrgInstall.Value = 100;
        TxtStatus.Text = "Đã gỡ bỏ đăng ký và lối tắt BHT Digital Whiteboard.";
        if (showMessageBox)
        {
            MessageBox.Show("Đã gỡ cài đặt BHT Digital Whiteboard khỏi hệ thống.", AppDisplayName, MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetExe, string workingDir, string description, string args = "")
    {
        // Use native Unicode COM IShellLinkW + IPersistFile (never mangles Unicode or non-ASCII paths into '?')
        var link = (IShellLinkW)new ShellLinkCoClass();
        link.SetPath(targetExe);
        link.SetWorkingDirectory(workingDir);
        link.SetDescription(description);
        if (!string.IsNullOrEmpty(args))
            link.SetArguments(args);
        link.SetIconLocation(targetExe, 0);

        var file = (System.Runtime.InteropServices.ComTypes.IPersistFile)link;
        file.Save(shortcutPath, true);
    }

    [System.Runtime.InteropServices.ComImport]
    [System.Runtime.InteropServices.Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCoClass { }

    [System.Runtime.InteropServices.ComImport]
    [System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
    [System.Runtime.InteropServices.Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([System.Runtime.InteropServices.Out, System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] System.Text.StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([System.Runtime.InteropServices.Out, System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] System.Text.StringBuilder pszName, int cchMaxName);
        void SetDescription([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([System.Runtime.InteropServices.Out, System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] System.Text.StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([System.Runtime.InteropServices.Out, System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] System.Text.StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([System.Runtime.InteropServices.Out, System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] System.Text.StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string pszFile);
    }

    private static void RegisterFileAssociation(string appExe)
    {
        using (var extKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.bhtwb"))
            extKey.SetValue("", "BHTDigitalWhiteboard.Project");

        using (var progKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\BHTDigitalWhiteboard.Project"))
        {
            progKey.SetValue("", "Dự án BHT Digital Whiteboard");
            using var iconKey = progKey.CreateSubKey("DefaultIcon");
            iconKey.SetValue("", $"\"{appExe}\",0");
            using var cmdKey = progKey.CreateSubKey(@"shell\open\command");
            cmdKey.SetValue("", $"\"{appExe}\" \"%1\"");
        }
    }

    private static void RegisterAddRemovePrograms(string installDir, string appExe, string uninstallExe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegKey);
        key.SetValue("DisplayName", AppDisplayName);
        key.SetValue("DisplayVersion", "1.0.0");
        key.SetValue("Publisher", "BHT Education Tech");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", appExe);
        key.SetValue("UninstallString", $"\"{uninstallExe}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
