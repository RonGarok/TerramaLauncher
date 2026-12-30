using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace TerraMaLauncher;

/// <summary>Inscrit Terrama dans le menu Multijoueur, pour le retrouver après avoir quitté.</summary>
internal static class ServerList
{
    private const byte End = 0, Text = 8, List = 9, Compound = 10;

    public static void EnsureCreated(string gameDirectory)
    {
        var file = Path.Combine(gameDirectory, "servers.dat");
        if (File.Exists(file))
            return; // la liste du joueur n'est jamais écrasée

        Directory.CreateDirectory(gameDirectory);
        using var stream = File.Create(file);
        WriteTag(stream, Compound, "");
        WriteTag(stream, List, "servers");
        stream.WriteByte(Compound);
        stream.Write([0, 0, 0, 1]); // un seul serveur
        WriteTag(stream, Text, "name");
        WriteString(stream, "Terrama V2");
        WriteTag(stream, Text, "ip");
        WriteString(stream, ServerConfig.Address);
        stream.WriteByte(End);
        stream.WriteByte(End);
    }

    private static void WriteTag(Stream stream, byte type, string name)
    {
        stream.WriteByte(type);
        WriteString(stream, name);
    }

    private static void WriteString(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> length = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)bytes.Length);
        stream.Write(length);
        stream.Write(bytes);
    }
}
