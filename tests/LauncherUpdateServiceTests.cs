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
              "body": "# Version 2.0.4\n- Nouveauté",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.4/TerramaLauncher-Setup-x64.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.4/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;

        var update = LauncherUpdateService.ParseRelease(release, new Version(2, 0, 3, 0), "# Version 2.0.3\n- Ancienne");

        Assert.IsNotNull(update);
        Assert.AreEqual(new Version(2, 0, 4, 0), update.Version);
        Assert.IsTrue(update.IsNewerVersion);
    }

    [TestMethod]
    public void ParseReleaseOffersSameVersionWhenItsChangelogIsMissingEntries()
    {
        const string release = """
            {
              "tag_name": "v2.0.3",
              "body": "# Version 2.0.3\n- Nouvelle entrée",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.3/TerramaLauncher-Setup-x64.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.3/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;

        var update = LauncherUpdateService.ParseRelease(
            release,
            new Version(2, 0, 3, 0),
            "# Version 2.0.3\n- Ancienne entrée");

        Assert.IsNotNull(update);
        Assert.IsFalse(update.IsNewerVersion);
        Assert.IsTrue(update.HasMissingChangelog);
    }

    [TestMethod]
    public void ParseReleaseDoesNotOfferUpdateWhenVersionAndChangelogMatch()
    {
        const string release = """
            {
              "tag_name": "v2.0.3",
              "body": "# Version 2.0.3\n- Même entrée",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.3/TerramaLauncher-Setup-x64.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.3/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;

        Assert.IsNull(LauncherUpdateService.ParseRelease(
            release,
            new Version(2, 0, 3, 0),
            "# Version 2.0.3\n- Même entrée"));
    }

    [TestMethod]
    public void ParseReleaseIgnoresUntrustedAssetUrls()
    {
        const string untrustedUrl = """
            {
              "tag_name": "v2.0.4",
              "body": "# Version 2.0.4\n- Nouveauté",
              "assets": [
                { "name": "TerramaLauncher-Setup-x64.exe", "browser_download_url": "https://example.com/installer.exe" },
                { "name": "TerramaLauncher-Setup-x64.exe.sha256", "browser_download_url": "https://github.com/RonGarok/TerramaLauncher/releases/download/v2.0.4/TerramaLauncher-Setup-x64.exe.sha256" }
              ]
            }
            """;

        Assert.IsNull(LauncherUpdateService.ParseRelease(untrustedUrl, new Version(2, 0, 3, 0), ""));
    }
}
