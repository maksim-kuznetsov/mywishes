using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyWishes.Api.Features.Products;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

/// <summary>
/// Фабрика, в которой все реальные <see cref="IProductResolver"/> заменены на управляемую
/// заглушку: интеграционные тесты эндпоинта никогда не выходят в сеть.
/// </summary>
public sealed class StubProductApiFactory : MyWishesApiFactory
{
    public static Func<string, Uri, ProductInfo?> Stub { get; set; } = (_, _) => null;

    private sealed class StubResolver : IProductResolver
    {
        public Marketplace Marketplace => Marketplace.Wildberries;

        public string UserAgent => "test";

        public Task<ProductInfo?> ResolveAsync(string id, Uri source, CancellationToken ct)
            => Task.FromResult(Stub(id, source));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IProductResolver>();
            services.AddSingleton<IProductResolver>(new StubResolver());
        });
    }
}

public class ProductEndpointsTests(StubProductApiFactory factory) : IClassFixture<StubProductApiFactory>
{
    // У каждого теста, доходящего до резолвера, свой id: синглтон-кэш MarketplaceResolver
    // живёт на всю фабрику, и общий id мог бы отдать результат соседнего теста (R4).
    private const string AnonymousUrl = "https://www.wildberries.ru/catalog/150129790/detail.aspx";
    private const string ResolvedUrl = "https://www.wildberries.ru/catalog/222222222/detail.aspx";
    private const string FailureUrl = "https://www.wildberries.ru/catalog/333333333/detail.aspx";

    [Fact]
    public async Task Anonymous_is_unauthorized()
    {
        var res = await factory.CreateApiClient().PostJsonAsync("/api/products/resolve", new { url = AnonymousUrl });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Invalid_url_is_validation_failed()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = "not a url" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(
            "validation_failed",
            (await res.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Empty_url_is_validation_failed()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = "" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(
            "validation_failed",
            (await res.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unsupported_host_is_rejected()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = "https://example.com/product/1" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(
            "unsupported_marketplace",
            (await res.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Supported_host_returns_resolved_payload()
    {
        StubProductApiFactory.Stub = (_, _) => new ProductInfo("Krossovki", "https://x/1.webp", 49990m, "RUB");
        var owner = await factory.CreateAuthenticatedClientAsync();

        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = ResolvedUrl });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.ReadJsonAsync();
        Assert.True(body.GetProperty("resolved").GetBoolean());
        Assert.Equal("wildberries", body.GetProperty("provider").GetString());
        Assert.Equal("Krossovki", body.GetProperty("title").GetString());
        Assert.Equal("https://x/1.webp", body.GetProperty("imageUrl").GetString());
        Assert.Equal(49990m, body.GetProperty("price").GetDecimal());
        Assert.Equal("RUB", body.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Supported_host_failure_returns_200_resolved_false()
    {
        StubProductApiFactory.Stub = (_, _) => null;
        var owner = await factory.CreateAuthenticatedClientAsync();

        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = FailureUrl });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.ReadJsonAsync();
        Assert.False(body.GetProperty("resolved").GetBoolean());
        Assert.Equal("wildberries", body.GetProperty("provider").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("title").ValueKind);
    }
}

/// <summary>Фабрика с выключенным резолвером: <c>Resolvers:Enabled=false</c> не регистрирует эндпоинт.</summary>
public sealed class DisabledResolverApiFactory : MyWishesApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Resolvers:Enabled", "false");
    }
}

public class DisabledResolverEndpointTests(DisabledResolverApiFactory factory) : IClassFixture<DisabledResolverApiFactory>
{
    private const string WbUrl = "https://www.wildberries.ru/catalog/150129790/detail.aspx";

    [Fact]
    public async Task Disabled_flag_registers_no_endpoint()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var res = await owner.PostJsonAsync("/api/products/resolve", new { url = WbUrl });

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
