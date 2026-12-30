namespace TerraMaLauncher;

/// <summary>
/// Réglages officiels du serveur. Aucun n'est modifiable depuis le launcher :
/// pour les changer, modifie ce fichier puis republie avec publish.ps1.
/// Les mods (Assets\Mods) sont intégrés à l'exécutable au moment de la compilation.
/// </summary>
internal static class ServerConfig
{
    public const string Address = "151.240.30.10:25535";
    public const string DevelopmentAddress = "151.240.30.13:25526";

    public static string AddressFor(bool useDevelopmentServer) =>
        useDevelopmentServer ? DevelopmentAddress : Address;

    // Réseaux sociaux. Lien vide = icône grisée.
    public static readonly string DiscordUrl = "https://discord.gg/sTnc6GMuRc";
    public static readonly string YouTubeUrl = "";
    public static readonly string InstagramUrl = "";

    public const string MinecraftVersion = "1.21.4";
    public const string NeoForgeVersion = "21.4.157";
    public const string NeoForgeInstallerSha512 = "1884bf58b65225d01e41ea1427733c1fd04238f7cfbd55f42362a32444c109c0c39ec23a94002f62338d4692dc232c321ef2808a8874a5a1ba1be5a2a4c495b2";

}
