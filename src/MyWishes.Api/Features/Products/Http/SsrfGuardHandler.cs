using System.Net;
using System.Net.Sockets;

namespace MyWishes.Api.Features.Products.Http;

/// <summary>
/// SSRF-защита на уровне HTTP: резолвит хост запроса и отклоняет обращение к частным,
/// служебным и зарезервированным адресам (loopback, RFC1918, link-local, CGNAT, ULA и т.п.).
/// Проверка схемы (https) выполняется отдельно — в <see cref="MarketplaceHosts.TryParse"/>.
/// </summary>
public sealed class SsrfGuardHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var uri = request.RequestUri;
        if (uri is null || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new HttpRequestException("SSRF guard: request has no host.");
        }

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(uri.Host, cancellationToken);
        }
        catch (SocketException ex)
        {
            throw new HttpRequestException($"SSRF guard: cannot resolve host '{uri.Host}'.", ex);
        }

        if (addresses.Length == 0)
        {
            throw new HttpRequestException($"SSRF guard: host '{uri.Host}' resolved to no addresses.");
        }

        // Если хост резолвится хотя бы в один небезопасный адрес — блокируем целиком
        // (защита от DNS rebinding и смешанных ответов).
        foreach (var address in addresses)
        {
            if (NetworkGuard.IsPrivateOrReserved(address))
            {
                throw new HttpRequestException(
                    $"SSRF guard: host '{uri.Host}' resolves to a private or reserved address.");
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
