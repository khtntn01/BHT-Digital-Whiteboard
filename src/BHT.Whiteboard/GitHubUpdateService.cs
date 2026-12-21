using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace BHT.Whiteboard;

public sealed record GitHubReleaseInfo(
    string TagName,
    string ReleaseNotes,
    string HtmlUrl,
    string? SetupDownloadUrl,
    string? PortableZipDownloadUrl,
    bool IsNewerThanCurrent);

public static class GitHubUpdateService
{
    public const string CurrentVersion = "1.5.0";
    public const string RepoOwner = "khtntn01";
    public const string RepoName = "BHT-Digital-Whiteboard";
    public static string RepoWebUrl => $"https://github.com/{RepoOwner}/{RepoName}";
    public static string ReleasesWebUrl => $"{RepoWebUrl}/releases";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"BHTDigitalWhiteboard/{CurrentVersion}");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static async Task<GitHubReleaseInfo?> CheckForUpdateAsync(CancellationToken ct = default)
    {
        try
        {
            string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            using var resp = await Http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            string tag = root.TryGetProperty("tag_name", out var tEl) ? tEl.GetString() ?? "" : "";
            string body = root.TryGetProperty("body", out var bEl) ? bEl.GetString() ?? "" : "";
            string htmlUrl = root.TryGetProperty("html_url", out var hEl) ? hEl.GetString() ?? ReleasesWebUrl : ReleasesWebUrl;

            string? setupUrl = null;
            string? zipUrl = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                    string dl = asset.TryGetProperty("browser_download_url", out var dEl) ? dEl.GetString() ?? "" : "";
                    if (name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                        setupUrl = dl;
                    else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        zipUrl = dl;
                }
            }

            bool newer = IsRemoteNewer(CurrentVersion, tag);
            return new GitHubReleaseInfo(tag, body, htmlUrl, setupUrl, zipUrl, newer);
        }
        catch
        {
            return null;
        }
    }

    public static bool IsRemoteNewer(string currentTag, string remoteTag)
    {
        if (!TryParseSemVer(currentTag, out var cur) || !TryParseSemVer(remoteTag, out var rem))
            return false;
        return rem > cur;
    }

    private static bool TryParseSemVer(string raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string clean = raw.Trim().TrimStart('v', 'V');
        int dash = clean.IndexOf('-');
        if (dash >= 0) clean = clean[..dash];
        return Version.TryParse(clean, out version!);
    }

    public static async Task<string> DownloadInstallerAsync(string downloadUrl, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        string targetPath = Path.Combine(Path.GetTempPath(), $"BHT_Digital_Whiteboard_Setup_{Guid.NewGuid():N}.exe");
        using var resp = await Http.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        long? total = resp.Content.Headers.ContentLength;
        await using var input = await resp.Content.ReadAsStreamAsync(ct);
        await using var output = File.Create(targetPath);

        byte[] buffer = new byte[81920];
        long readTotal = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            readTotal += read;
            if (total.HasValue && total.Value > 0)
                progress?.Report((int)Math.Clamp(readTotal * 100 / total.Value, 0, 100));
        }

        return targetPath;
    }

    public static void LaunchUpdaterAndExit(string setupExePath)
    {
        string currentDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        // Launch downloaded Setup installer; if user installed into a folder, pass --silent-install "<dir>" so it updates in place
        // If running from portable or interactive preference, launching Setup directly also lets user upgrade cleanly.
        bool looksInstalled = File.Exists(Path.Combine(currentDir, "Uninstall.exe"));
        string args = looksInstalled ? $"--silent-install \"{currentDir}\"" : "";
        Process.Start(new ProcessStartInfo(setupExePath, args) { UseShellExecute = true });
        System.Windows.Application.Current.Shutdown();
    }
}
