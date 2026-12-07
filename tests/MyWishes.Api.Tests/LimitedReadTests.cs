using MyWishes.Api.Features.Products.Http;

namespace MyWishes.Api.Tests;

public class LimitedReadTests
{
    [Fact]
    public async Task Reads_body_up_to_limit()
    {
        using var content = new ByteArrayContent([1, 2, 3, 4]);
        var result = await LimitedRead.AsBytesAsync(content, 100, default);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, result);
    }

    [Fact]
    public async Task Returns_null_when_body_exceeds_limit()
    {
        using var content = new ByteArrayContent(new byte[200]);
        Assert.Null(await LimitedRead.AsBytesAsync(content, 100, default));
    }
}
