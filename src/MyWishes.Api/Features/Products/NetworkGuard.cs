using System.Net;
using System.Net.Sockets;

namespace MyWishes.Api.Features.Products;

/// <summary>
/// Защита от SSRF: блокирует частные, служебные и зарезервированные адреса,
/// к которым небезопасно обращаться из бэкенда, скачивающего данные по ссылке.
/// </summary>
public static class NetworkGuard
{
    public static bool IsPrivateOrReserved(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // Нормализуем IPv4-mapped (::ffff:a.b.c.d), чтобы не обойти проверку IPv4.
            if (address.IsIPv4MappedToIPv6)
            {
                return IsPrivateOrReserved(address.MapToIPv4());
            }

            if (address.IsIPv6LinkLocal) // fe80::/10
            {
                return true;
            }

            var bytes = address.GetAddressBytes();
            return (bytes[0] & 0xFE) == 0xFC; // fc00::/7 (ULA)
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] switch
            {
                0 => true,                                          // 0.0.0.0/8 ("this network")
                10 => true,                                         // 10/8
                127 => true,                                        // 127/8
                172 => (b[1] & 0xF0) == 16,                         // 172.16/12
                192 => b[1] == 168,                                 // 192.168/16
                169 => b[1] == 254,                                 // 169.254/16 (link-local)
                100 => (b[1] & 0xC0) == 64,                         // 100.64/10 (CGNAT)
                >= 224 => true,                                     // multicast 224/4 + reserved/broadcast 240/4
                _ => false,
            };
        }

        // Неизвестное семейство адресов — безопаснее заблокировать.
        return true;
    }
}
