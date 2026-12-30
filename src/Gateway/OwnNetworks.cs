using System.Net;
using System.Net.NetworkInformation;

namespace Platform.Gateway;

internal static class OwnNetworks
{
    private const int ByteBits = 8;

    public static IEnumerable<IPNetwork> Find() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(network => network.OperationalStatus == OperationalStatus.Up)
        .SelectMany(network => network.GetIPProperties().UnicastAddresses)
        .Select(own => Around(own.Address, own.PrefixLength))
        .Distinct();

    public static IPNetwork Around(IPAddress address, int length)
    {
        ArgumentNullException.ThrowIfNull(address);
        var bytes = address.GetAddressBytes();

        for (var index = 0; index < bytes.Length; index++)
        {
            var kept = Math.Clamp(length - (index * ByteBits), 0, ByteBits);
            bytes[index] &= (byte)(byte.MaxValue << (ByteBits - kept));
        }

        return new IPNetwork(new IPAddress(bytes), length);
    }
}
