using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PartyGameHelper.Server;

/// <summary>Tells the person who starts the server which addresses to open, on this computer and on the home Wi-Fi.</summary>
public static class StartMessage
{
    /// <param name="listening">Addresses as the server reports them. 0.0.0.0 means every network, and can't be opened itself.</param>
    /// <param name="home">Addresses of this computer on the home network.</param>
    public static string Write(IEnumerable<string> listening, IReadOnlyList<string> home)
    {
        var lines = new List<string> { "", "PartyGameHelper is running. Open one of these in a browser:" };
        foreach (var address in listening.Select(a => new Uri(a.Replace("*", "0.0.0.0").Replace("+", "0.0.0.0"))))
        {
            var everywhere = address.Host is "0.0.0.0" or "[::]";
            lines.Add($"  This computer:  {address.Scheme}://{(everywhere ? "localhost" : address.Host)}:{address.Port}");
            foreach (var ip in everywhere ? home : [])
            {
                lines.Add($"  Phone:          {address.Scheme}://{ip}:{address.Port}");
                lines.Add($"  TV:             {address.Scheme}://{ip}:{address.Port}/tv");
            }
        }

        lines.Add("Phones and TVs have to be on the same Wi-Fi. Keep this window open while you play. Press Ctrl+C to stop.");
        lines.Add("");
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>Only networks with a router, which leaves out the ones that exist inside this computer.</summary>
    public static IReadOnlyList<string> HomeAddresses()
    {
        try
        {
            return [.. NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => n.GetIPProperties())
                .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                .SelectMany(p => p.UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString()).Distinct()];
        }
        catch (NetworkInformationException)
        {
            return []; // The address for this computer is still shown.
        }
    }
}
