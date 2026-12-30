using System.IO;

namespace TerraMaLauncher;

internal static class LauncherPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TerraMa");

    public static string GameDirectory => Path.Combine(Root, "game");
    public static string ServerModsDirectory => Path.Combine(Root, "server-mods");
    public static string QuarantineDirectory => Path.Combine(Root, "fichiers-retires");
    public static string CacheDirectory => Path.Combine(Root, "cache");
    public static string SettingsFile => Path.Combine(Root, "settings.json");
}
