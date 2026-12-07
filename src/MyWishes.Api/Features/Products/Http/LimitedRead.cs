using System.Text;

namespace MyWishes.Api.Features.Products.Http;

/// <summary>
/// Читает тело HTTP-ответа с жёстким ограничением размера, чтобы не выесть память
/// на больших (или вредоносных) ответах. Обрыв по лимиту — не ошибка.
/// </summary>
public static class LimitedRead
{
    private const int DefaultBufferSize = 81_920; // 80 KiB

    /// <summary>
    /// Читает не более <paramref name="maxBytes"/> байт тела и декодирует их как UTF-8.
    /// Если тело длиннее лимита, возвращается его усечённый префикс без исключения.
    /// </summary>
    public static async Task<string> AsStringAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        using var stream = await content.ReadAsStreamAsync(ct);

        var bufferSize = Math.Min(DefaultBufferSize, maxBytes);
        var buffer = new byte[bufferSize];
        using var captured = new MemoryStream();

        while (captured.Length < maxBytes)
        {
            var remaining = maxBytes - (int)captured.Length;
            var toRead = Math.Min(buffer.Length, remaining);
            var read = await stream.ReadAsync(buffer.AsMemory(0, toRead), ct);
            if (read == 0)
            {
                break;
            }

            captured.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(captured.GetBuffer(), 0, (int)captured.Length);
    }

    /// <summary>
    /// Читает не более <paramref name="maxBytes"/> байт тела. Тело длиннее лимита —
    /// <c>null</c> (в отличие от <see cref="AsStringAsync"/>, усечение недопустимо).
    /// </summary>
    public static async Task<byte[]?> AsBytesAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        using var stream = await content.ReadAsStreamAsync(ct);
        using var captured = new MemoryStream();
        var buffer = new byte[Math.Min(DefaultBufferSize, maxBytes)];

        while (true)
        {
            var read = await stream.ReadAsync(buffer, ct);
            if (read == 0)
            {
                break;
            }

            if (captured.Length + read > maxBytes)
            {
                return null;
            }

            captured.Write(buffer, 0, read);
        }

        return captured.ToArray();
    }
}
