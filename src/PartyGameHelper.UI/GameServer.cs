using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;

namespace PartyGameHelper.UI;

/// <summary>The game server, which passes the board to a TV. The web app always talks to the server it came from.</summary>
public class GameServer(HttpClient? http)
{
    /// <summary>Null when no server is known yet.</summary>
    public HttpClient? Http { get; protected set; } = http;

    /// <summary>True when a person can point the app to a server, such as one on a computer at home.</summary>
    public virtual bool CanBeChosen => false;

    /// <summary>Switches to the server at an address from <see cref="HomeNetwork.Read"/>.</summary>
    public virtual void Choose(Uri address) => throw new NotSupportedException();
}

/// <summary>
/// Reaches a game server on a computer in the same home. Such a server has no certificate, so the connection isn't
/// encrypted. That is why only addresses that can't lead out of a home network are accepted.
/// </summary>
public static class HomeNetwork
{
    /// <summary>The port in the server's launch settings, for when only the computer's address is typed.</summary>
    public const int UsualPort = 5168;

    /// <summary>Reads what a person typed, such as "192.168.1.20", or returns null when it isn't a home network address.</summary>
    public static Uri? Read(string typed)
    {
        typed = typed.Trim();
        if (typed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            typed = typed["http://".Length..];
        typed = typed.Split('/')[0];

        var parts = typed.Split(':');
        var port = UsualPort;
        if (parts.Length > 2 || (parts.Length == 2 && !(int.TryParse(parts[1], out port) && port is > 0 and <= 65535)))
            return null;

        // Four numbers, because .NET also reads "20" and "192.168.276" as addresses.
        return parts[0].Split('.').Length == 4 && IPAddress.TryParse(parts[0], out var address) && IsAtHome(address)
            ? new Uri($"http://{address}:{port}/")
            : null;
    }

    /// <summary>
    /// A client that talks to that one server. It uses .NET's own connections, so Android's ban on unencrypted traffic
    /// stays in force for everything else in the app. It never follows a redirect or a proxy to somewhere else.
    /// </summary>
    [UnsupportedOSPlatform("browser")]
    public static HttpClient Connect(Uri address) =>
        new(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false }) { BaseAddress = address };

    private static bool IsAtHome(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork
        && address.GetAddressBytes() is var b
        && (b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168));
}
