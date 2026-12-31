using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace TerraMaLauncher;

internal sealed record LauncherUpdate(
    Version Version,
    Uri InstallerUri,
    Uri ChecksumUri,
    bool IsNewerVersion,
    bool HasMissingChangelog);

internal sealed class LauncherUpdateService
{
    private const string ReleasesUrl = "https://api.github.com/repos/RonGarok/TerramaLauncher/releases/latest";
    private const string InstallerName = "TerramaLauncher-Setup-x64.exe";
    private const string ChecksumName = InstallerName + ".sha256";
    private static readonly HttpClient Client = CreateClient();

    public async Task<LauncherUpdate?> CheckAsync(
        Version currentVersion,
        string currentChangelog,
        CancellationToken cancellationToken)
    {
        using var response = await Client.GetAsync(ReleasesUrl, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseRelease(json, currentVersion, currentChangelog);
    }

    public async Task StartInstallerAsync(LauncherUpdate update, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(Path.GetTempPath(), "TerramaLauncher-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        var installerPath = Path.Combine(directory, InstallerName);
        using (var installerResponse = await Client.GetAsync(update.InstallerUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            installerResponse.EnsureSuccessStatusCode();
            await using var destination = File.Create(installerPath);
            await installerResponse.Content.CopyToAsync(destination, cancellationToken);
        }

        using var checksumResponse = await Client.GetAsync(update.ChecksumUri, cancellationToken);
        checksumResponse.EnsureSuccessStatusCode();
        var expectedHash = (await checksumResponse.Content.ReadAsStringAsync(cancellationToken)).Trim();
        await using var installer = File.OpenRead(installerPath);
        var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(installer, cancellationToken));
        if (!string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("La vérification de sécurité de l'installateur a échoué.");

        var process = Process.Start(new ProcessStartInfo(installerPath, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS")
        {
            UseShellExecute = true
        });
        if (process is null)
            throw new InvalidOperationException("Windows n'a pas démarré l'installateur.");
    }

    internal static LauncherUpdate? ParseRelease(string json, Version currentVersion, string currentChangelog)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("tag_name", out var tagElement) ||
            !Version.TryParse(tagElement.GetString()?.TrimStart('v', 'V'), out var releaseVersion) ||
            !root.TryGetProperty("assets", out var assets) ||
            assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        releaseVersion = NormalizeVersion(releaseVersion);
        var normalizedCurrentVersion = NormalizeVersion(currentVersion);
        var isNewerVersion = releaseVersion > normalizedCurrentVersion;
        if (releaseVersion < normalizedCurrentVersion)
            return null;

        var releaseNotes = root.TryGetProperty("body", out var bodyElement)
            ? bodyElement.GetString() ?? string.Empty
            : string.Empty;
        var hasMissingChangelog = HasMissingChangelogEntries(releaseNotes, currentChangelog);
        if (!isNewerVersion && !hasMissingChangelog)
            return null;

        Uri? installerUri = null;
        Uri? checksumUri = null;
        foreach (var asset in assets.EnumerateArray())
        {
            if (!asset.TryGetProperty("name", out var nameElement) ||
                !asset.TryGetProperty("browser_download_url", out var urlElement) ||
                !Uri.TryCreate(urlElement.GetString(), UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                uri.Host != "github.com")
            {
                continue;
            }

            var name = nameElement.GetString();
            if (name == InstallerName)
                installerUri = uri;
            else if (name == ChecksumName)
                checksumUri = uri;
        }

        return installerUri is not null && checksumUri is not null
            ? new LauncherUpdate(releaseVersion, installerUri, checksumUri, isNewerVersion, hasMissingChangelog)
            : null;
    }

    private static bool HasMissingChangelogEntries(string releaseNotes, string currentChangelog)
    {
        var entries = releaseNotes
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.StartsWith('#') || line.StartsWith("- ", StringComparison.Ordinal))
            .ToArray();
        if (entries.Length == 0)
            return false;

        var currentEntries = new HashSet<string>(
            currentChangelog.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim()),
            StringComparer.OrdinalIgnoreCase);
        return entries.Any(entry => !currentEntries.Contains(entry));
    }

    private static Version NormalizeVersion(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TerramaLauncher");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
