using System.IO;
using System.Reflection;
using System.Text.Json;

namespace TerraMaLauncher;

internal sealed class MenuPackService
{
    private const string ResourceName = "Pack/terrama-menu.zip";
    private const string FileName = "Terrama Menu.zip";

    public async Task EnforceAsync(string gameDirectory, CancellationToken cancellationToken)
    {
        var resourcePacks = Path.Combine(gameDirectory, "resourcepacks");
        Directory.CreateDirectory(resourcePacks);

        await using (var menu = typeof(MenuPackService).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException("Le pack du menu n'est pas intégré à cette version du launcher."))
        await using (var target = File.Create(Path.Combine(resourcePacks, FileName)))
            await menu.CopyToAsync(target, cancellationToken);

        SelectMenuPack(Path.Combine(gameDirectory, "options.txt"));
    }

    private static void SelectMenuPack(string optionsFile)
    {
        var lines = File.Exists(optionsFile)
            ? File.ReadAllLines(optionsFile).ToList()
            : new List<string>();
        var selected = "resourcePacks:" + JsonSerializer.Serialize(
            new[] { "vanilla", "mod_resources", "file/" + FileName });

        var index = lines.FindIndex(line => line.StartsWith("resourcePacks:", StringComparison.Ordinal));
        if (index < 0)
            lines.Add(selected);
        else
            lines[index] = selected;

        File.WriteAllLines(optionsFile, lines);
    }
}
