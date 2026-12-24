using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace AsistenteWindows.Services;

/// <summary>Enciende un equipo de la misma red enviando el «paquete mágico» a su dirección MAC.</summary>
public static class WakeOnLan
{
    public static byte[]? Packet(string mac)
    {
        var hex = mac.Replace(":", "").Replace("-", "");
        if (hex.Length != 12 || !hex.All(char.IsAsciiHexDigit))
        {
            return null;
        }
        var address = Convert.FromHexString(hex);
        return [.. Enumerable.Repeat((byte)0xFF, 6), .. Enumerable.Range(0, 16).SelectMany(_ => address)];
    }

    // La dirección de difusión de cada red activa, además de la general.
    private static IEnumerable<IPAddress> Broadcasts()
    {
        yield return IPAddress.Broadcast;
        var addresses = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
        foreach (var address in addresses)
        {
            var ip = address.Address.GetAddressBytes();
            var mask = address.IPv4Mask.GetAddressBytes();
            yield return new IPAddress([.. ip.Select((b, i) => (byte)(b | ~mask[i]))]);
        }
    }

    /// <summary>Devuelve cuántas direcciones MAC válidas se usaron (vienen separadas por espacios).</summary>
    public static async Task<int> SendAsync(string macs)
    {
        var packets = macs.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Packet).OfType<byte[]>().ToList();
        using var client = new UdpClient { EnableBroadcast = true };
        foreach (var target in Broadcasts().Distinct().ToList())
        {
            foreach (var packet in packets)
            {
                try
                {
                    await client.SendAsync(packet, packet.Length, new IPEndPoint(target, 9));
                }
                catch (SocketException)
                {
                    // Un adaptador sin salida no impide probar los demás.
                }
            }
        }
        return packets.Count;
    }
}
