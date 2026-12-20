using System.Windows;

namespace BHT.Installer;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Any(a => a.Equals("--silent-install", StringComparison.OrdinalIgnoreCase)))
        {
            string? dir = e.Args.SkipWhile(a => !a.Equals("--silent-install", StringComparison.OrdinalIgnoreCase)).Skip(1).FirstOrDefault();
            var win = new InstallerWindow(false);
            if (!string.IsNullOrWhiteSpace(dir))
                win.SetInstallDir(dir);
            int code = await win.RunSilentInstallAsync();
            Shutdown(code);
            return;
        }

        if (e.Args.Any(a => a.Equals("--silent-uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            var win = new InstallerWindow(true);
            int code = await win.RunSilentUninstallAsync();
            Shutdown(code);
            return;
        }

        bool isUninstall = e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
        var mainWin = new InstallerWindow(isUninstall);
        mainWin.Show();
    }
}
