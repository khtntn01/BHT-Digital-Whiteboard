using System.Windows;

namespace BHT.Whiteboard;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        if (e.Args.Length > 0 && System.IO.File.Exists(e.Args[0]))
        {
            window.OpenProjectFile(e.Args[0]);
        }
        window.Show();
    }
}
