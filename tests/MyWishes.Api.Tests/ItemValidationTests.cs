using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class ItemValidationTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private sealed record Seed(HttpClient Owner, string ListId);

    private static object Item(
        string title = "Item",
        string? url = null,
        string? imageUrl = null,
        decimal? price = 100m) => new
    {
        title,
        description = (string?)null,
        url,
        imageUrl,
        price,
        currency = "RUB",
        priority = "High",
    };

    private static async Task<Seed> SeedAsync(MyWishesApiFactory factory)
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var list = await (await owner.PostJsonAsync("/api/wishlists", new
        {
            title = "List",
            description = (string?)null,
            occasionType = "Birthday",
            birthdayDate = "2099-05-14",
            visibility = "Unlisted",
            themePreset = "minimalism",
        })).ReadJsonAsync();

        return new Seed(owner, list.GetProperty("id").GetString()!);
    }

    [Fact]
    public async Task Javascript_url_is_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(url: "javascript:alert(1)"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "validation_failed",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Data_url_is_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(url: "data:text/html,<script>1</script>"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Absolute_http_url_is_accepted()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(url: "https://example.com/gift"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Relative_image_url_is_accepted()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(imageUrl: "/uploads/2026/12/x.png"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Javascript_image_url_is_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(imageUrl: "javascript:alert(1)"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Protocol_relative_image_url_is_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(imageUrl: "//evil.example.com/x.png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Price_above_numeric_12_2_is_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item(price: 10_000_000_000m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_javascript_url_is_rejected()
    {
        var seed = await SeedAsync(factory);
        var created = await (await seed.Owner.PostJsonAsync(
            $"/api/wishlists/{seed.ListId}/items", Item())).ReadJsonAsync();
        var itemId = created.GetProperty("id").GetString();

        var response = await seed.Owner.PutJsonAsync($"/api/items/{itemId}", Item(url: "javascript:alert(1)"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
