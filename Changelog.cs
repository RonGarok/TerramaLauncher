using System.IO;
using System.Text;

namespace TerraMaLauncher;

internal sealed record ChangelogLine(string Text, bool IsTitle);

/// <summary>Lit changelog.txt, intégré à l'exécutable à la compilation.</summary>
internal static class Changelog
{
    public static IReadOnlyList<ChangelogLine> Load()
    {
        return Parse(ReadText());
    }

    internal static string ReadText()
    {
        using var stream = typeof(Changelog).Assembly.GetManifestResourceStream("changelog.txt");
        if (stream is null)
            return string.Empty;

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    internal static IReadOnlyList<ChangelogLine> Parse(string text)
    {
        var lines = new List<ChangelogLine>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
                continue;

            if (line.StartsWith('#'))
                lines.Add(new ChangelogLine(line.TrimStart('#').Trim(), true));
            else
                lines.Add(new ChangelogLine(line.StartsWith("- ", StringComparison.Ordinal) ? "• " + line[2..] : line, false));
        }

        return lines;
    }
}
