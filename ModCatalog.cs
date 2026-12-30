namespace TerraMaLauncher;

internal sealed record ModCredit(string Name, string Version, string Credit, string Target);

// Liste affichée dans l'onglet Mods. Les mods serveur sont séparés du client.
internal static class ModCatalog
{
    public static IReadOnlyList<ModCredit> Entries { get; } =
    [
        new("Factions", "1.2.0", "Auteur non indiqué", "Client"),
        new("Indium (JAR fourni)", "1.0.1", "MCreator", "Client et serveur"),
        new("Just Enough Items (JEI)", "20.0.0.4", "mezz", "Client"),
        new("Jobify", "1.0.1", "Auteur non indiqué", "Client"),
        new("MultiKit", "1.0.0", "MultiKit", "Client et serveur"),
        new("Multiworld", "1.21.2", "isaiah", "Client"),
        new("Xaero's Minimap", "26.5.0", "xaero96", "Client"),
        new("Shop Mod", "1.4.3", "Antigravity", "Client et serveur")
    ];
}
