using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Net.Http;
using System.IO;
using CmlLib.Core;
using CmlLib.Core.Installers;

namespace TerraMaLauncher;

internal sealed class ModPackInstaller
{
    private const string MinecraftVersion = ServerConfig.MinecraftVersion;
    private const string NeoForgeVersion = ServerConfig.NeoForgeVersion;
    private const string ModResourcePrefix = "Mods/";
    private const string ServerModResourcePrefix = "ServerMods/";
    private const string InstallerSha512 = ServerConfig.NeoForgeInstallerSha512;
    private const string InstallerUrl = $"https://maven.neoforged.net/releases/net/neoforged/neoforge/{NeoForgeVersion}/neoforge-{NeoForgeVersion}-installer.jar";
    private static readonly HttpClient Http = new();

    public async Task<string> InstallAsync(IProgress<string> progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(LauncherPaths.Root);
        Directory.CreateDirectory(LauncherPaths.GameDirectory);

        progress.Report($"Téléchargement de Minecraft {MinecraftVersion}…");
        var minecraft = new MinecraftLauncher(LauncherPaths.GameDirectory);
        var fileProgress = new Progress<InstallerProgressChangedEventArgs>(item =>
            progress.Report($"Minecraft : {item.Name}"));
        await minecraft.InstallAsync(MinecraftVersion, fileProgress, null, cancellationToken);

        var baseVersion = await minecraft.GetVersionAsync(MinecraftVersion, cancellationToken);
        var javaPath = minecraft.GetJavaPath(baseVersion);
        if (string.IsNullOrWhiteSpace(javaPath) || !File.Exists(javaPath))
            throw new FileNotFoundException("Java 21 n'a pas été installé avec Minecraft. Relance l'installation ou installe Java 21.");

        var versionId = FindNeoForgeVersion();
        if (versionId is null)
        {
            progress.Report($"Téléchargement de NeoForge {NeoForgeVersion}…");
            var installerJar = await DownloadInstallerAsync(cancellationToken);
            progress.Report("Installation de NeoForge…");
            EnsureLauncherProfile(LauncherPaths.GameDirectory);
            await RunInstallerAsync(javaPath, installerJar, cancellationToken);
            versionId = FindNeoForgeVersion();
            if (versionId is null)
                throw new InvalidDataException($"L'installateur NeoForge n'a pas créé de profil {MinecraftVersion}-{NeoForgeVersion}.");
        }

        progress.Report("Vérification des fichiers NeoForge…");
        var neoForgeProgress = new Progress<InstallerProgressChangedEventArgs>(item =>
            progress.Report($"NeoForge : {item.Name}"));
        await minecraft.InstallAsync(versionId, neoForgeProgress, null, cancellationToken);

        progress.Report("Installation des mods du serveur…");
        SyncMods(Path.Combine(LauncherPaths.GameDirectory, "mods"), LauncherPaths.QuarantineDirectory);

        progress.Report("Préparation des mods serveur…");
        SyncServerMods(LauncherPaths.ServerModsDirectory);

        progress.Report("Installation du menu Terrama…");
        await new MenuPackService().EnforceAsync(LauncherPaths.GameDirectory, cancellationToken);
        ServerList.EnsureCreated(LauncherPaths.GameDirectory);

        return versionId;
    }

    public string? FindNeoForgeVersion()
    {
        var versionsDirectory = Path.Combine(LauncherPaths.GameDirectory, "versions");
        if (!Directory.Exists(versionsDirectory))
            return null;

        foreach (var file in Directory.EnumerateFiles(versionsDirectory, "*.json", SearchOption.AllDirectories))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                var root = document.RootElement;
                var id = root.TryGetProperty("id", out var idNode) ? idNode.GetString() : null;
                var inherited = root.TryGetProperty("inheritsFrom", out var parentNode) ? parentNode.GetString() : null;
                if (id is not null &&
                    id.Contains("neoforge", StringComparison.OrdinalIgnoreCase) &&
                    id.Contains(NeoForgeVersion, StringComparison.Ordinal) &&
                    (inherited == MinecraftVersion || id.Contains(MinecraftVersion, StringComparison.Ordinal)))
                    return id;
            }
            catch (JsonException)
            {
                continue;
            }
        }

        return null;
    }

    // L'installateur NeoForge refuse un dossier sans ce fichier, que seul le
    // launcher officiel crée d'habitude. Un profil vide lui suffit.
    internal static void EnsureLauncherProfile(string gameDirectory)
    {
        var profiles = Path.Combine(gameDirectory, "launcher_profiles.json");
        if (!File.Exists(profiles))
            File.WriteAllText(profiles, """{"profiles":{}}""");
    }

    private static async Task<string> DownloadInstallerAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(LauncherPaths.CacheDirectory);
        var destination = Path.Combine(LauncherPaths.CacheDirectory, $"neoforge-{NeoForgeVersion}-installer.jar");
        if (File.Exists(destination) && await HasExpectedHashAsync(destination, cancellationToken))
            return destination;

        var temporaryFile = destination + ".download";
        try
        {
            using var response = await Http.GetAsync(InstallerUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var target = new FileStream(temporaryFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                await source.CopyToAsync(target, cancellationToken);

            if (!await HasExpectedHashAsync(temporaryFile, cancellationToken))
                throw new InvalidDataException("L'installateur NeoForge téléchargé ne correspond pas à l'empreinte officielle.");

            File.Move(temporaryFile, destination, overwrite: true);
            return destination;
        }
        finally
        {
            if (File.Exists(temporaryFile))
                File.Delete(temporaryFile);
        }
    }

    private static async Task<bool> HasExpectedHashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA512.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexStringLower(hash) == InstallerSha512;
    }

    private static async Task RunInstallerAsync(string javaPath, string installerJar, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = javaPath,
            WorkingDirectory = LauncherPaths.GameDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-jar");
        startInfo.ArgumentList.Add(installerJar);
        startInfo.ArgumentList.Add("--installClient");
        startInfo.ArgumentList.Add(LauncherPaths.GameDirectory);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Impossible de démarrer l'installateur NeoForge.");
        var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var standardError = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            var output = (await standardOutput) + Environment.NewLine + (await standardError);
            var details = output.Length > 2000 ? output[^2000..] : output;
            throw new InvalidOperationException($"L'installation de NeoForge a échoué (code {process.ExitCode}).{Environment.NewLine}{details}");
        }
    }

    /// <summary>
    /// Le dossier mods doit contenir exactement les mods intégrés au launcher.
    /// Les autres JAR sont déplacés (jamais supprimés) dans « fichiers-retires ».
    /// </summary>
    internal static void SyncMods(string modsDirectory, string quarantineDirectory)
    {
        var assembly = typeof(ModPackInstaller).Assembly;
        var official = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ModResourcePrefix, StringComparison.Ordinal))
            .ToDictionary(name => name[ModResourcePrefix.Length..], StringComparer.OrdinalIgnoreCase);
        if (official.Count == 0)
            throw new InvalidDataException("Aucun mod n'est intégré à cette version du launcher.");

        Directory.CreateDirectory(modsDirectory);
        var extras = Directory.GetFiles(modsDirectory, "*.jar")
            .Where(file => !official.ContainsKey(Path.GetFileName(file)))
            .ToList();
        if (extras.Count > 0)
        {
            var target = Path.Combine(quarantineDirectory, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff"));
            Directory.CreateDirectory(target);
            foreach (var file in extras)
                File.Move(file, Path.Combine(target, Path.GetFileName(file)));
        }

        foreach (var (fileName, resourceName) in official)
        {
            using var source = assembly.GetManifestResourceStream(resourceName)!;
            using var destination = File.Create(Path.Combine(modsDirectory, fileName));
            source.CopyTo(destination);
        }
    }

    internal static void SyncServerMods(string destinationDirectory)
    {
        var assembly = typeof(ModPackInstaller).Assembly;
        var mods = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ServerModResourcePrefix, StringComparison.Ordinal))
            .ToList();
        if (mods.Count == 0)
            throw new InvalidDataException("Aucun mod serveur n'est intégré à cette version du launcher.");

        Directory.CreateDirectory(destinationDirectory);
        foreach (var resourceName in mods)
        {
            var fileName = resourceName[ServerModResourcePrefix.Length..];
            using var source = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidDataException($"Le mod serveur intégré est introuvable : {fileName}");
            using var destination = File.Create(Path.Combine(destinationDirectory, fileName));
            source.CopyTo(destination);
        }
    }
}
