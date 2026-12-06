using System.Net;
using System.Net.Sockets;

namespace MyWishes.Api.Features.Products.Http;

/// <summary>
/// SSRF-защита для исходящих HTTP-запросов: резолвит хост и отклоняет обращение к частным,
/// служебным и зарезервированным адресам (loopback, RFC1918, link-local, CGNAT, ULA и т.п.).
/// Защита ставится через <see cref="SocketsHttpHandler.ConnectCallback"/>, чтобы приклеить
/// (pin) проверенный IP к самому соединению и закрыть DNS-rebinding/TOCTOU-окно: адрес
/// проверяется ровно один раз — тот, к которому затем идёт подключение.
/// Проверка схемы (https) выполняется отдельно — в <see cref="MarketplaceHosts.TryParse"/>.
/// </summary>
public static class SsrfGuard
{
    /// <summary>Настраивает <paramref name="handler"/> на проверку адреса при подключении.</summary>
    public static void Configure(SocketsHttpHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        handler.ConnectCallback = ConnectAsync;
    }

    private static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new HttpRequestException("SSRF guard: request has no host.");
        }

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException)
        {
            throw new HttpRequestException($"SSRF guard: cannot resolve host '{host}'.", ex);
        }

        if (addresses.Length == 0)
        {
            throw new HttpRequestException($"SSRF guard: host '{host}' resolved to no addresses.");
        }

        // Fail closed: если хост резолвится хотя бы в один небезопасный адрес — блокируем целиком.
        foreach (var address in addresses)
        {
            if (NetworkGuard.IsPrivateOrReserved(address))
            {
                throw new HttpRequestException(
                    $"SSRF guard: host '{host}' resolves to a private or reserved address.");
            }
        }

        // Подключаемся строго к проверенному IP, а не к имени: повторного DNS-резолва нет.
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken)
                .ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
