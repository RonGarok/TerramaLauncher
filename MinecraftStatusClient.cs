using System.Buffers.Binary;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace TerraMaLauncher;

internal sealed record MinecraftServerStatus(bool Online, int? PlayersOnline, int? PlayersMax, string? Version, string? Motd);

internal static class MinecraftStatusClient
{
    private const int ProtocolVersion = 769;

    public static async Task<MinecraftServerStatus> PingAsync(ServerAddress address, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));

        using var client = new TcpClient();
        await client.ConnectAsync(address.Host, address.Port, timeout.Token);

        await using var stream = client.GetStream();
        var handshake = new List<byte> { 0x00 };
        WriteVarInt(handshake, ProtocolVersion);
        WriteString(handshake, address.Host);
        Span<byte> port = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(port, (ushort)address.Port);
        handshake.AddRange(port.ToArray());
        handshake.Add(0x01);
        await WritePacketAsync(stream, handshake, timeout.Token);
        await WritePacketAsync(stream, new byte[] { 0x00 }, timeout.Token);

        var packetLength = await ReadVarIntAsync(stream, timeout.Token);
        if (packetLength is < 2 or > 1_048_576)
            throw new InvalidDataException("La réponse du serveur Minecraft est invalide.");

        var packetId = await ReadVarIntAsync(stream, timeout.Token);
        if (packetId != 0)
            throw new InvalidDataException("Le serveur a répondu avec un paquet inattendu.");

        var jsonLength = await ReadVarIntAsync(stream, timeout.Token);
        if (jsonLength < 1 || jsonLength > packetLength)
            throw new InvalidDataException("La réponse de statut du serveur est invalide.");

        var jsonBytes = new byte[jsonLength];
        await stream.ReadExactlyAsync(jsonBytes, timeout.Token);
        using var document = JsonDocument.Parse(DecodeJson(jsonBytes));
        var root = document.RootElement;
        int? online = null;
        int? maximum = null;
        string? version = null;

        if (root.TryGetProperty("players", out var players))
        {
            if (players.TryGetProperty("online", out var onlineNode) && onlineNode.TryGetInt32(out var onlineValue))
                online = onlineValue;
            if (players.TryGetProperty("max", out var maxNode) && maxNode.TryGetInt32(out var maxValue))
                maximum = maxValue;
        }

        if (root.TryGetProperty("version", out var versionNode) &&
            versionNode.TryGetProperty("name", out var nameNode))
            version = nameNode.GetString();

        var motd = root.TryGetProperty("description", out var description)
            ? ReadDescription(description)
            : null;

        return new MinecraftServerStatus(true, online, maximum, version, motd);
    }

    private static string DecodeJson(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    private static string? ReadDescription(JsonElement description)
    {
        var text = new StringBuilder();
        AppendComponent(description, text);

        var value = RemoveFormattingCodes(text.ToString()).Trim();
        return value.Length > 0 ? value : null;
    }

    private static void AppendComponent(JsonElement component, StringBuilder text)
    {
        if (component.ValueKind == JsonValueKind.String)
        {
            text.Append(component.GetString());
            return;
        }

        if (component.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in component.EnumerateArray())
                AppendComponent(child, text);
            return;
        }

        if (component.ValueKind != JsonValueKind.Object)
            return;

        if (component.TryGetProperty("text", out var literal) && literal.ValueKind == JsonValueKind.String)
            text.Append(literal.GetString());
        else if (component.TryGetProperty("fallback", out var fallback) && fallback.ValueKind == JsonValueKind.String)
            text.Append(fallback.GetString());

        if (component.TryGetProperty("extra", out var extra))
            AppendComponent(extra, text);
    }

    private static string RemoveFormattingCodes(string value)
    {
        var result = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] == '\u00A7' && index + 1 < value.Length)
            {
                index++;
                continue;
            }

            result.Append(value[index]);
        }

        return result.ToString();
    }

    private static async Task WritePacketAsync(NetworkStream stream, IReadOnlyCollection<byte> payload, CancellationToken cancellationToken)
    {
        var packet = new List<byte>();
        WriteVarInt(packet, payload.Count);
        packet.AddRange(payload);
        await stream.WriteAsync(packet.ToArray(), cancellationToken);
    }

    private static void WriteString(List<byte> destination, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteVarInt(destination, bytes.Length);
        destination.AddRange(bytes);
    }

    private static void WriteVarInt(List<byte> destination, int value)
    {
        while ((value & ~0x7F) != 0)
        {
            destination.Add((byte)((value & 0x7F) | 0x80));
            value >>>= 7;
        }
        destination.Add((byte)value);
    }

    private static async Task<int> ReadVarIntAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var value = 0;
        var position = 0;
        var buffer = new byte[1];

        while (position < 35)
        {
            await stream.ReadExactlyAsync(buffer, cancellationToken);
            var current = buffer[0];
            value |= (current & 0x7F) << position;
            if ((current & 0x80) == 0)
                return value;
            position += 7;
        }

        throw new InvalidDataException("La réponse du serveur contient un VarInt invalide.");
    }
}
