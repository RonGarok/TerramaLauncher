using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TerraMaLauncher.Tests;

[TestClass]
public sealed class ModPackInstallerTests
{
    [TestMethod]
    public void SyncModsMovesUnknownJarsAside()
    {
        var root = NewDirectory();
        try
        {
            var mods = Path.Combine(root, "mods");
            var quarantine = Path.Combine(root, "quarantine");
            Directory.CreateDirectory(mods);
            File.WriteAllText(Path.Combine(mods, "ajout-joueur.jar"), "x");

            ModPackInstaller.SyncMods(mods, quarantine);

            Assert.IsFalse(File.Exists(Path.Combine(mods, "ajout-joueur.jar")));
            Assert.AreEqual(1, Directory.GetFiles(quarantine, "ajout-joueur.jar", SearchOption.AllDirectories).Length);
            Assert.IsTrue(Directory.GetFiles(mods, "*.jar").Length > 0);
            Assert.IsFalse(File.Exists(Path.Combine(mods, "TAB v5.5.0 1.21.4 - 1.21.5.jar")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void SyncServerModsCopiesBundledServerModsOnly()
    {
        var root = NewDirectory();
        try
        {
            var serverMods = Path.Combine(root, "server-mods");
            Directory.CreateDirectory(serverMods);
            var extra = Path.Combine(serverMods, "autre-mod.jar");
            File.WriteAllText(extra, "conservé");

            ModPackInstaller.SyncServerMods(serverMods);

            Assert.IsTrue(new FileInfo(Path.Combine(serverMods, "TAB v5.5.0 1.21.4 - 1.21.5.jar")).Length > 0);
            Assert.AreEqual("conservé", File.ReadAllText(extra));
            Assert.IsFalse(File.Exists(Path.Combine(serverMods, "SimpleLogin-NeoForge-1.17.0.jar")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "TerraMaLauncherTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
