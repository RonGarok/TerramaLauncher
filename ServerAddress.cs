using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace TerraMaLauncher;

internal readonly record struct ServerAddress(string Host, int Port)
{
    public static bool TryParse(string input, out ServerAddress address, out string error)
    {
        address = default;
        error = "Entre un nom de serveur ou une adresse IP valide.";
        var value = input.Trim();
        if (value.Length == 0)
        {
            error = "L'adresse du serveur est vide.";
            return false;
        }

        string host;
        var port = 25565;

        if (value.StartsWith("[", StringComparison.Ordinal))
        {
            var closingBracket = value.IndexOf(']');
            if (closingBracket < 0)
                return false;

            host = value[1..closingBracket];
            var remainder = value[(closingBracket + 1)..];
            if (remainder.Length > 0 &&
                (!remainder.StartsWith(':') || !TryReadPort(remainder[1..], out port)))
                return false;

            if (!IPAddress.TryParse(host, out var ipv6) || ipv6.AddressFamily != AddressFamily.InterNetworkV6)
                return false;
        }
        else
        {
            var colonCount = value.Count(character => character == ':');
            if (colonCount == 1)
            {
                var separator = value.LastIndexOf(':');
                if (!TryReadPort(value[(separator + 1)..], out port))
                    return false;
                host = value[..separator];
            }
            else
            {
                host = value;
            }

            if (!IPAddress.TryParse(host, out _) &&
                (Uri.CheckHostName(host) != UriHostNameType.Dns || host.Contains(' ')))
                return false;
        }

        if (host.Length == 0)
            return false;

        address = new ServerAddress(host, port);
        error = "";
        return true;
    }

    private static bool TryReadPort(string value, out int port)
    {
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out port)
            && port is > 0 and <= 65535;
    }
}
