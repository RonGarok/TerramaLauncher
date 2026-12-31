using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TerraMaLauncher.Tests;

[TestClass]
public sealed class LauncherUpdateServiceTests
{
    [TestMethod]
    public void ParseReleaseReturnsInstallerOnlyForANewerVersionWithChecksum()
    {
        const string release = """
            {
              "tag_name": "v2.0.4",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.4/TerramaLauncher-Setup-x64.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.4/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;

        var update = LauncherUpdateService.ParseRelease(release, new Version(2, 0, 3, 0));

        Assert.IsNotNull(update);
        Assert.AreEqual(new Version(2, 0, 4, 0), update.Version);
    }

    [TestMethod]
    public void ParseReleaseIgnoresCurrentVersionAndUntrustedAssetUrls()
    {
        const string sameVersion = """
            {
              "tag_name": "v2.0.3",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.3/TerramaLauncher-Setup-x64.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.3/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;
        const string untrustedUrl = """
            {
              "tag_name": "v2.0.4",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://example.com/installer.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.4/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;

        Assert.IsNull(LauncherUpdateService.ParseRelease(sameVersion, new Version(2, 0, 3, 0)));
        Assert.IsNull(LauncherUpdateService.ParseRelease(untrustedUrl, new Version(2, 0, 3, 0)));
    }
}
