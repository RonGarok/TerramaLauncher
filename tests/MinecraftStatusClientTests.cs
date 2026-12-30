using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TerraMaLauncher.Tests;

[TestClass]
public sealed class MinecraftStatusClientTests
{
    [TestMethod]
    public void ParsesHostnameAndPort()
    {
        var parsed = ServerAddress.TryParse("play.terrama.example:25570", out var address, out var error);

        Assert.IsTrue(parsed, error);
        Assert.AreEqual("play.terrama.example", address.Host);
        Assert.AreEqual(25570, address.Port);
    }

    [TestMethod]
    public void ParsesIpv6WithPort()
    {
        var parsed = ServerAddress.TryParse("[::1]:25565", out var address, out var error);

        Assert.IsTrue(parsed, error);
        Assert.AreEqual("::1", address.Host);
        Assert.AreEqual(25565, address.Port);
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("play.example:0")]
    [DataRow("play.example:65536")]
    [DataRow("not a host")]
    public void RejectsInvalidAddress(string value)
    {
        Assert.IsFalse(ServerAddress.TryParse(value, out _, out _));
    }

    [TestMethod]
    public async Task ReadsStatusPacketFromMinecraftServer()
    {
        var statusJson = Encoding.UTF8.GetBytes(
            """{"version":{"name":"NeoForge 1.21.4"},"players":{"online":4,"max":20},"description":{"text":"§aCafé ","extra":[{"text":"☀"}]}}""");
        var status = await QueryStatusAsync(statusJson);

        Assert.IsTrue(status.Online);
        Assert.AreEqual(4, status.PlayersOnline);
        Assert.AreEqual(20, status.PlayersMax);
        Assert.AreEqual("NeoForge 1.21.4", status.Version);
        Assert.AreEqual("Café ☀", status.Motd);
    }

    [TestMethod]
    public async Task ReadsMotdWhenResponseContainsMalformedUtf8()
    {
        var statusJson = Encoding.ASCII.GetBytes("{\"description\":\"Caf");
        statusJson = [.. statusJson, 0xE9, .. Encoding.ASCII.GetBytes("\"}")];

        var status = await QueryStatusAsync(statusJson);

        Assert.AreEqual("Café", status.Motd);
    }

    private static async Task<MinecraftServerStatus> QueryStatusAsync(byte[] statusJson)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();

            var handshake = await ReadPacketAsync(stream);
            Assert.AreEqual(0, handshake[0]);
            Assert.AreEqual(769, ReadVarInt(handshake, 1, out var protocolLength));
            Assert.AreEqual("127.0.0.1", ReadString(handshake, 1 + protocolLength, out _));

            var request = await ReadPacketAsync(stream);
            CollectionAssert.AreEqual(new byte[] { 0 }, request);

            var payload = new List<byte> { 0 };
            WriteVarInt(payload, statusJson.Length);
            payload.AddRange(statusJson);
            var frame = new List<byte>();
            WriteVarInt(frame, payload.Count);
            frame.AddRange(payload);
            await stream.WriteAsync(frame.ToArray());
        });

        var status = await MinecraftStatusClient.PingAsync(
            new ServerAddress("127.0.0.1", port),
            CancellationToken.None);
        await serverTask;
        return status;
    }

    private static async Task<byte[]> ReadPacketAsync(NetworkStream stream)
    {
        var length = await ReadVarIntAsync(stream);
        var packet = new byte[length];
        await stream.ReadExactlyAsync(packet);
        return packet;
    }

    private static async Task<int> ReadVarIntAsync(NetworkStream stream)
    {
        var value = 0;
        var position = 0;
        var buffer = new byte[1];
        do
        {
            await stream.ReadExactlyAsync(buffer);
            value |= (buffer[0] & 0x7F) << position;
            position += 7;
        } while ((buffer[0] & 0x80) != 0 && position < 35);
        return value;
    }

    private static int ReadVarInt(byte[] data, int offset, out int bytesRead)
    {
        var value = 0;
        var position = 0;
        bytesRead = 0;
        byte current;
        do
        {
            current = data[offset + bytesRead];
            value |= (current & 0x7F) << position;
            position += 7;
            bytesRead++;
        } while ((current & 0x80) != 0 && position < 35);
        return value;
    }

    private static string ReadString(byte[] data, int offset, out int bytesRead)
    {
        var length = ReadVarInt(data, offset, out var prefixLength);
        bytesRead = prefixLength + length;
        return Encoding.UTF8.GetString(data, offset + prefixLength, length);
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
}
