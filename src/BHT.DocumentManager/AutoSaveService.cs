using System.IO;
using System.Windows.Threading;
using BHT.Core.Models;

namespace BHT.DocumentManager;

public sealed class AutoSaveService : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly Func<IReadOnlyList<BoardDocument>> _getDocuments;
    private readonly Func<bool> _hasDirtyChanges;
    public string AutoSaveDirectory { get; }

    public event EventHandler<DateTime>? AutoSaved;

    public AutoSaveService(
        Func<IReadOnlyList<BoardDocument>> getDocuments,
        Func<bool> hasDirtyChanges,
        int intervalSeconds = 20,
        string? customAutoSaveDir = null)
    {
        _getDocuments = getDocuments;
        _hasDirtyChanges = hasDirtyChanges;
        AutoSaveDirectory = customAutoSaveDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BHTDigitalWhiteboard", "autosave");

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(Math.Max(5, intervalSeconds))
        };
        _timer.Tick += (_, _) => RunAutoSave();
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    public void UpdateInterval(int seconds)
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(5, seconds));
    }

    public void RunAutoSave()
    {
        if (!_hasDirtyChanges()) return;
        try
        {
            Directory.CreateDirectory(AutoSaveDirectory);
            var docs = _getDocuments();
            foreach (var doc in docs)
            {
                string path = Path.Combine(AutoSaveDirectory, $"{doc.Id}.bhtwb");
                ProjectSerializer.Save(doc, path);
            }
            AutoSaved?.Invoke(this, DateTime.Now);
        }
        catch
        {
            // Never crash UI on transient autosave IO failure
        }
    }

    public List<(string Path, BoardDocument Document)> LoadRecoverableDocuments()
    {
        var list = new List<(string, BoardDocument)>();
        if (!Directory.Exists(AutoSaveDirectory)) return list;

        foreach (var file in Directory.GetFiles(AutoSaveDirectory, "*.bhtwb"))
        {
            try
            {
                var doc = ProjectSerializer.Load(file);
                list.Add((file, doc));
            }
            catch { }
        }
        return list;
    }

    public void ClearRecoveryFiles()
    {
        if (!Directory.Exists(AutoSaveDirectory)) return;
        foreach (var file in Directory.GetFiles(AutoSaveDirectory, "*.bhtwb"))
        {
            try { File.Delete(file); } catch { }
        }
    }

    public void Dispose() => _timer.Stop();
}
