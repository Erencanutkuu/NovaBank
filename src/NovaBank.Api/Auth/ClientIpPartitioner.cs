using System.Net;
using System.Net.Sockets;

namespace NovaBank.Api.Auth;

// Rate limit için istemci IP anahtarı üretir.
// IPv6 istemcileri /64 ön ekine göre gruplanır; böylece aynı alt ağda adres değiştirerek sınır aşılamaz.
public static class ClientIpPartitioner
{
    public static string GetPartitionKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6 && !IPAddress.IsLoopback(address))
        {
            Span<byte> bytes = stackalloc byte[16];
            if (address.TryWriteBytes(bytes, out _))
            {
                bytes[8..].Clear();
                return $"{new IPAddress(bytes)}/64";
            }
        }

        return address.ToString();
    }
}
