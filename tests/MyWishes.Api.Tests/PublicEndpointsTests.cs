using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class PublicEndpointsTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private static object NewWishlist(string visibility, string title = "Birthday") => new
    {
        title,
        description = "Wishes",
        occasionType = "Birthday",
        birthdayDate = "2099-05-14",
        visibility,
        themePreset = "minimalism",
    };

    [Fact]
    public async Task Unknown_slug_returns_not_found()
    {
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/public/wishlists/missing-slug");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Unlisted_list_is_public_by_link_but_noindex()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var created = await (await owner.PostJsonAsync("/api/wishlists", NewWishlist("Unlisted")))
            .ReadJsonAsync();
        var slug = created.GetProperty("slug").GetString();

        var anonymous = factory.CreateApiClient();
        var response = await anonymous.GetAsync($"/api/public/wishlists/{slug}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Robots-Tag"));
        Assert.Contains("noindex", string.Join(",", response.Headers.GetValues("X-Robots-Tag")));

        var payload = await response.ReadJsonAsync();
        Assert.Equal("Birthday", payload.GetProperty("title").GetString());
        Assert.Equal(0, payload.GetProperty("itemCount").GetInt32());
        Assert.Equal(0, payload.GetProperty("reservedCount").GetInt32());
        Assert.Equal("Birthday", payload.GetProperty("occasionType").GetString());
    }

    [Fact]
    public async Task Public_list_is_indexable()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var created = await (await owner.PostJsonAsync("/api/wishlists", NewWishlist("Public")))
            .ReadJsonAsync();
        var slug = created.GetProperty("slug").GetString();

        var anonymous = factory.CreateApiClient();
        var response = await anonymous.GetAsync($"/api/public/wishlists/{slug}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("X-Robots-Tag"));
    }
}
