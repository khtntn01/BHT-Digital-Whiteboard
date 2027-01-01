using System.IO;
using System.Text.Json;

namespace BHT.Settings;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string SettingsDirectory { get; }
    public string SettingsFilePath { get; }
    public AppSettings Current { get; private set; }

    public SettingsService(string? customDirectory = null)
    {
        SettingsDirectory = customDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BHTDigitalWhiteboard");
        SettingsFilePath = Path.Combine(SettingsDirectory, "settings.json");
        Current = Load();
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.AutoBeautifyEnabled = false;
                    loaded.GoogleModel = AppSettings.NormalizeGoogleModel(loaded.GoogleModel);
                    loaded.OpenAiModel = AppSettings.NormalizeOpenAiModel(loaded.OpenAiModel);
                    Current = loaded;
                    return loaded;
                }
            }
        }
        catch
        {
            // Fallback to default settings if file is corrupted
        }
        Current = new AppSettings();
        return Current;
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        var json = JsonSerializer.Serialize(Current, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    public void AddRecentFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        Current.RecentFiles.RemoveAll(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase));
        Current.RecentFiles.Insert(0, filePath);
        if (Current.RecentFiles.Count > 12)
            Current.RecentFiles.RemoveRange(12, Current.RecentFiles.Count - 12);
        Save();
    }
}
