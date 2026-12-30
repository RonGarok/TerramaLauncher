using System.IO;
using System.Text.Json;

namespace TerraMaLauncher;

/// <summary>Seuls les réglages propres au PC du joueur sont enregistrés.</summary>
internal sealed class LauncherSettings
{
    public const int DefaultRamMb = 4096;
    public const int MinimumRamMb = 2048;

    public int RamMb { get; set; } = DefaultRamMb;
    public bool UseDevelopmentServer { get; set; }

    public static LauncherSettings Load()
    {
        if (!File.Exists(LauncherPaths.SettingsFile))
            return new LauncherSettings();

        var json = File.ReadAllText(LauncherPaths.SettingsFile);
        return JsonSerializer.Deserialize<LauncherSettings>(json)
            ?? throw new InvalidDataException("Le fichier de configuration est vide ou invalide.");
    }

    public void Save()
    {
        Directory.CreateDirectory(LauncherPaths.Root);
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(LauncherPaths.SettingsFile, json);
    }
}
