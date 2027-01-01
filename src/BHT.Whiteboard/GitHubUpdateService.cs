using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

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
    public const string CurrentVersion = "1.10.0";
    public const string RepoOwner = "khtntn01";
    public const string RepoName = "BHT-Digital-Whiteboard";
    public static string RepoWebUrl => $"https://github.com/{RepoOwner}/{RepoName}";
    public static string ReleasesWebUrl => $"{RepoWebUrl}/releases";

    private static readonly HttpClient Http = CreateHttpClient(allowAutoRedirect: true);
    private static readonly HttpClient NoRedirectHttp = CreateHttpClient(allowAutoRedirect: false);

    private static HttpClient CreateHttpClient(bool allowAutoRedirect)
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = allowAutoRedirect };
        var c = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"BHTDigitalWhiteboard/{CurrentVersion}");
        return c;
    }

    public static async Task<GitHubReleaseInfo?> CheckForUpdateAsync(CancellationToken ct = default)
    {
        // 1. Try GitHub REST API first (includes full release notes when not rate-limited)
        var apiResult = await CheckViaApiAsync(ct);
        if (apiResult != null) return apiResult;

        // 2. Fallback to GitHub web redirect (immune to api.github.com 60 req/hr 403 rate limit!)
        return await CheckViaWebRedirectAsync(ct);
    }

    private static async Task<GitHubReleaseInfo?> CheckViaApiAsync(CancellationToken ct)
    {
        try
        {
            string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await Http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            string tag = root.TryGetProperty("tag_name", out var tEl) ? tEl.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(tag)) return null;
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

    private static async Task<GitHubReleaseInfo?> CheckViaWebRedirectAsync(CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, $"{ReleasesWebUrl}/latest");
            using var resp = await NoRedirectHttp.SendAsync(req, ct);
            if (resp.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.MovedPermanently or HttpStatusCode.RedirectKeepVerb or HttpStatusCode.SeeOther))
                return null;

            string? location = resp.Headers.Location?.ToString();
            string? tag = ExtractTagFromReleaseLocation(location);
            if (string.IsNullOrWhiteSpace(tag)) return null;

            string htmlUrl = $"{ReleasesWebUrl}/tag/{tag}";
            string? setupUrl = $"{ReleasesWebUrl}/download/{tag}/BHT_Digital_Whiteboard_Setup.exe";
            string? zipUrl = $"{ReleasesWebUrl}/download/{tag}/BHT_Digital_Whiteboard_Portable.zip";

            try
            {
                string expandedHtml = await Http.GetStringAsync($"{ReleasesWebUrl}/expanded_assets/{Uri.EscapeDataString(tag)}", ct);
                var parsed = ParseAssetsFromExpandedHtml(expandedHtml, tag);
                if (!string.IsNullOrEmpty(parsed.SetupUrl)) setupUrl = parsed.SetupUrl;
                if (!string.IsNullOrEmpty(parsed.ZipUrl)) zipUrl = parsed.ZipUrl;
            }
            catch { }

            bool newer = IsRemoteNewer(CurrentVersion, tag);
            string notes = $"Phát hiện bản phát hành {tag} mới nhất trên GitHub (kết nối trực tiếp không qua API).";
            return new GitHubReleaseInfo(tag, notes, htmlUrl, setupUrl, zipUrl, newer);
        }
        catch
        {
            return null;
        }
    }

    public static string? ExtractTagFromReleaseLocation(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        const string marker = "/releases/tag/";
        int idx = location.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;
        string raw = location[(idx + marker.Length)..];
        int q = raw.IndexOfAny(new[] { '?', '#', '/' });
        if (q >= 0) raw = raw[..q];
        raw = Uri.UnescapeDataString(raw).Trim();
        return string.IsNullOrEmpty(raw) ? null : raw;
    }

    public static (string? SetupUrl, string? ZipUrl) ParseAssetsFromExpandedHtml(string html, string tag)
    {
        if (string.IsNullOrWhiteSpace(html) || string.IsNullOrWhiteSpace(tag)) return (null, null);
        string pattern = $@"/releases/download/{Regex.Escape(tag)}/[^""'<>\s]+";
        string? setupUrl = null;
        string? zipUrl = null;
        foreach (Match m in Regex.Matches(html, pattern, RegexOptions.IgnoreCase))
        {
            string full = $"https://github.com/{RepoOwner}/{RepoName}{m.Value}";
            if (setupUrl == null && m.Value.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                setupUrl = full;
            else if (zipUrl == null && m.Value.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                zipUrl = full;
        }
        return (setupUrl, zipUrl);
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
