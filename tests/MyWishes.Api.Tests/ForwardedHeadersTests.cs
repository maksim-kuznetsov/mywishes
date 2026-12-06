using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class ForwardedHeadersTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    [Fact]
    public void Forwarded_headers_trust_all_proxies()
    {
        var options = factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedProto));
        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedFor));
        Assert.Empty(options.KnownProxies);
        Assert.Empty(options.KnownIPNetworks);
    }
}
