using BHT.Whiteboard;

namespace BHT.Tests;

public class GitHubUpdateServiceTests
{
    [Fact]
    public void GitHubUpdateService_ParsesWebRedirectAndExpandedAssets_WhenApiRateLimited()
    {
        string? tag = GitHubUpdateService.ExtractTagFromReleaseLocation(
            "https://github.com/khtntn01/BHT-Digital-Whiteboard/releases/tag/v1.8.0?ref=latest");
        Assert.Equal("v1.8.0", tag);
        Assert.True(GitHubUpdateService.IsRemoteNewer("1.7.3", tag!));
        Assert.False(GitHubUpdateService.IsRemoteNewer("1.8.0", tag!));

        string sampleHtml = """
            <a href="/khtntn01/BHT-Digital-Whiteboard/releases/download/v1.8.0/BHT_Digital_Whiteboard_Portable.zip">zip</a>
            <a href="/khtntn01/BHT-Digital-Whiteboard/releases/download/v1.8.0/BHT_Digital_Whiteboard_Setup.exe">exe</a>
            """;
        var (setupUrl, zipUrl) = GitHubUpdateService.ParseAssetsFromExpandedHtml(sampleHtml, "v1.8.0");
        Assert.Equal("https://github.com/khtntn01/BHT-Digital-Whiteboard/releases/download/v1.8.0/BHT_Digital_Whiteboard_Setup.exe", setupUrl);
        Assert.Equal("https://github.com/khtntn01/BHT-Digital-Whiteboard/releases/download/v1.8.0/BHT_Digital_Whiteboard_Portable.zip", zipUrl);
    }
}
