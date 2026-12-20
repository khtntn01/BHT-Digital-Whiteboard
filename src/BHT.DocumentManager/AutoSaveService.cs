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
    public string LastSessionDirectory => Path.Combine(AutoSaveDirectory, "last_session");
    private string SessionLockPath => Path.Combine(AutoSaveDirectory, "active_session.lock");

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

    public static bool HasMeaningfulContent(BoardDocument doc) =>
        doc.Pages.Any(p => p.Strokes.Count > 0 || p.Elements.Count > 0);

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    public void UpdateInterval(int seconds)
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(5, seconds));
    }

    /// <summary>
    /// Checks whether the previous session terminated unexpectedly (lock file still present).
    /// Returns crash-recovery documents ONLY when an unclean shutdown occurred with non-empty content,
    /// archives snapshots to last_session, clears crash snapshots so they never repeat, and marks a new active session.
    /// </summary>
    public List<(string Path, BoardDocument Document)> BeginSessionAndConsumeCrashRecovery()
    {
        var crashRecovered = new List<(string Path, BoardDocument Document)>();
        try
        {
            Directory.CreateDirectory(AutoSaveDirectory);
            bool wasUnclean = File.Exists(SessionLockPath);
            var nonEmpty = LoadRecoverableDocuments();

            if (nonEmpty.Count > 0)
            {
                // Preserve non-empty snapshots in last_session so user can always restore via File menu
                SaveDocumentsToDirectory(nonEmpty.Select(x => x.Document).ToList(), LastSessionDirectory);
                if (wasUnclean)
                    crashRecovered.AddRange(nonEmpty);
            }

            // Always clear root crash-recovery snapshots so prompt never repeats across restarts
            ClearRecoveryFiles();
            File.WriteAllText(SessionLockPath, DateTime.UtcNow.ToString("O"));
        }
        catch
        {
            // Ignore IO errors on startup
        }

        Start();
        return crashRecovered;
    }

    public void RunAutoSave()
    {
        if (!_hasDirtyChanges()) return;
        try
        {
            var docs = _getDocuments().Where(HasMeaningfulContent).ToList();
            if (docs.Count == 0) return;

            SaveDocumentsToDirectory(docs, AutoSaveDirectory);
            AutoSaved?.Invoke(this, DateTime.Now);
        }
        catch
        {
            // Never crash UI on transient autosave IO failure
        }
    }

    /// <summary>
    /// Called on normal application close: archives any unsaved work into last_session
    /// and removes the crash lock &amp; crash snapshots so next normal launch opens cleanly.
    /// </summary>
    public void EndSessionCleanly()
    {
        Stop();
        try
        {
            if (_hasDirtyChanges())
            {
                var docs = _getDocuments().Where(HasMeaningfulContent).ToList();
                if (docs.Count > 0)
                    SaveDocumentsToDirectory(docs, LastSessionDirectory);
            }

            ClearRecoveryFiles();
            if (File.Exists(SessionLockPath))
                File.Delete(SessionLockPath);
        }
        catch
        {
            // Never block window close on IO error
        }
    }

    public List<(string Path, BoardDocument Document)> LoadRecoverableDocuments() =>
        LoadDocumentsFromDirectory(AutoSaveDirectory);

    public List<(string Path, BoardDocument Document)> LoadLastSessionDocuments() =>
        LoadDocumentsFromDirectory(LastSessionDirectory);

    public void ClearRecoveryFiles()
    {
        if (!Directory.Exists(AutoSaveDirectory)) return;
        foreach (var file in Directory.GetFiles(AutoSaveDirectory, "*.bhtwb"))
        {
            try { File.Delete(file); } catch { }
        }
    }

    private static void SaveDocumentsToDirectory(IReadOnlyList<BoardDocument> docs, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var existing in Directory.GetFiles(targetDir, "*.bhtwb"))
        {
            try { File.Delete(existing); } catch { }
        }
        foreach (var doc in docs)
        {
            string path = Path.Combine(targetDir, $"{doc.Id}.bhtwb");
            ProjectSerializer.Save(doc, path);
        }
    }

    private static List<(string Path, BoardDocument Document)> LoadDocumentsFromDirectory(string dir)
    {
        var list = new List<(string, BoardDocument)>();
        if (!Directory.Exists(dir)) return list;

        foreach (var file in Directory.GetFiles(dir, "*.bhtwb"))
        {
            try
            {
                var doc = ProjectSerializer.Load(file);
                if (HasMeaningfulContent(doc))
                    list.Add((file, doc));
            }
            catch { }
        }
        return list;
    }

    public void Dispose() => _timer.Stop();
}
