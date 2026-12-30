using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TerraMaLauncher.Tests;

[TestClass]
public sealed class LauncherSetupTests
{
    [TestMethod]
    public async Task MenuPackIsInstalledAndSelectedWithoutChangingOtherOptions()
    {
        var gameDirectory = NewDirectory();
        try
        {
            var optionsFile = Path.Combine(gameDirectory, "options.txt");
            File.WriteAllLines(optionsFile,
            [
                "resourcePacks:" + JsonSerializer.Serialize(new[] { "vanilla", "file/other.zip" }),
                "resourcePackCloud:prompt"
            ]);

            await new MenuPackService().EnforceAsync(gameDirectory, CancellationToken.None);

            Assert.IsTrue(new FileInfo(Path.Combine(gameDirectory, "resourcepacks", "Terrama Menu.zip")).Length > 0);
            CollectionAssert.AreEqual(
                new[] { "vanilla", "mod_resources", "file/Terrama Menu.zip" },
                JsonSerializer.Deserialize<string[]>(File.ReadAllLines(optionsFile)[0]["resourcePacks:".Length..]));
            Assert.AreEqual("resourcePackCloud:prompt", File.ReadAllLines(optionsFile)[1]);
        }
        finally
        {
            Directory.Delete(gameDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void ServerIsAddedToNewListButExistingListIsPreserved()
    {
        var gameDirectory = NewDirectory();
        try
        {
            ServerList.EnsureCreated(gameDirectory);
            var serversFile = Path.Combine(gameDirectory, "servers.dat");
            Assert.IsTrue(Encoding.UTF8.GetString(File.ReadAllBytes(serversFile)).Contains(ServerConfig.Address, StringComparison.Ordinal));

            var existing = new byte[] { 1, 2, 3 };
            File.WriteAllBytes(serversFile, existing);
            ServerList.EnsureCreated(gameDirectory);

            CollectionAssert.AreEqual(existing, File.ReadAllBytes(serversFile));
        }
        finally
        {
            Directory.Delete(gameDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void ServerSelectionResolvesToClassicOrDevelopmentAddress()
    {
        Assert.AreEqual("151.240.30.10:25535", ServerConfig.AddressFor(false));
        Assert.AreEqual("151.240.30.13:25526", ServerConfig.AddressFor(true));
    }

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "TerraMaLauncherTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
