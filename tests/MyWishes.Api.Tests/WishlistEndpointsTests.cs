using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class WishlistEndpointsTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private static object NewWishlist(string title = "My birthday") => new
    {
        title,
        description = "Wishes",
        occasionType = "Birthday",
        birthdayDate = "2027-05-14",
        visibility = "Unlisted",
        themePreset = "minimalism",
    };

    private static object NewItem(string title) => new
    {
        title,
        description = (string?)null,
        url = "https://example.com/gift",
        imageUrl = (string?)null,
        price = 199.99m,
        currency = "RUB",
        priority = "High",
    };

    [Fact]
    public async Task Requires_authentication()
    {
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/wishlists");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Full_crud_flow_works()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var created = await (await client.PostJsonAsync("/api/wishlists", NewWishlist())).ReadJsonAsync();
        var id = created.GetProperty("id").GetString();
        var slug = created.GetProperty("slug").GetString();
        Assert.Equal(10, slug!.Length);

        var item1 = await (await client.PostJsonAsync($"/api/wishlists/{id}/items", NewItem("First"))).ReadJsonAsync();
        var item2 = await (await client.PostJsonAsync($"/api/wishlists/{id}/items", NewItem("Second"))).ReadJsonAsync();
        Assert.Equal(0, item1.GetProperty("sortOrder").GetInt32());
        Assert.Equal(1, item2.GetProperty("sortOrder").GetInt32());
        Assert.False(item1.GetProperty("isReserved").GetBoolean());

        var detail = await (await client.GetAsync($"/api/wishlists/{id}")).ReadJsonAsync();
        Assert.Equal(2, detail.GetProperty("itemCount").GetInt32());
        Assert.Equal(0, detail.GetProperty("reservedCount").GetInt32());

        var reorder = await client.PutJsonAsync($"/api/wishlists/{id}/items/order", new
        {
            itemIds = new[] { item2.GetProperty("id").GetString(), item1.GetProperty("id").GetString() },
        });
        Assert.Equal(HttpStatusCode.OK, reorder.StatusCode);

        var list = await (await client.GetAsync("/api/wishlists")).ReadJsonAsync();
        Assert.Equal(1, list.GetArrayLength());

        var update = await client.PutJsonAsync($"/api/wishlists/{id}", new
        {
            title = "Renamed",
            description = (string?)null,
            occasionType = "NewYear",
            birthdayDate = (string?)null,
            visibility = "Public",
            themePreset = "festive",
            hideReservationsFromOwner = true,
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal("Renamed", (await update.ReadJsonAsync()).GetProperty("title").GetString());

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteWithCsrfAsync($"/api/items/{item1.GetProperty("id").GetString()}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await client.DeleteWithCsrfAsync($"/api/wishlists/{id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/wishlists/{id}")).StatusCode);
    }

    [Fact]
    public async Task Other_users_cannot_touch_foreign_list()
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var created = await (await owner.PostJsonAsync("/api/wishlists", NewWishlist())).ReadJsonAsync();
        var id = created.GetProperty("id").GetString();

        var stranger = await factory.CreateAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/wishlists/{id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await stranger.PostJsonAsync($"/api/wishlists/{id}/items", NewItem("x"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await stranger.DeleteWithCsrfAsync($"/api/wishlists/{id}")).StatusCode);
    }

    [Fact]
    public async Task Invalid_theme_preset_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostJsonAsync("/api/wishlists", new
        {
            title = "Test",
            description = (string?)null,
            occasionType = "Birthday",
            birthdayDate = (string?)null,
            visibility = "Unlisted",
            themePreset = "unknown-theme",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var payload = await response.ReadJsonAsync();
        Assert.Equal("validation_failed", payload.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Regenerate_slug_changes_and_stays_unique()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var created = await (await client.PostJsonAsync("/api/wishlists", NewWishlist())).ReadJsonAsync();
        var id = created.GetProperty("id").GetString();
        var before = created.GetProperty("slug").GetString();

        var regenerated = await client.PostJsonAsync($"/api/wishlists/{id}/regenerate-slug", new { });
        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        var after = (await regenerated.ReadJsonAsync()).GetProperty("slug").GetString();

        Assert.NotEqual(before, after);
        Assert.Equal(10, after!.Length);
        Assert.Equal(after, (await (await client.GetAsync($"/api/wishlists/{id}")).ReadJsonAsync()).GetProperty("slug").GetString());
    }

    [Fact]
    public async Task List_items_returns_owned_items_ordered()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var created = await (await client.PostJsonAsync("/api/wishlists", NewWishlist())).ReadJsonAsync();
        var id = created.GetProperty("id").GetString();
        await client.PostJsonAsync($"/api/wishlists/{id}/items", NewItem("First"));
        await client.PostJsonAsync($"/api/wishlists/{id}/items", NewItem("Second"));

        var items = await (await client.GetAsync($"/api/wishlists/{id}/items")).ReadJsonAsync();

        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("First", items[0].GetProperty("title").GetString());
        Assert.Equal(0, items[0].GetProperty("sortOrder").GetInt32());
        Assert.Equal(1, items[1].GetProperty("sortOrder").GetInt32());
    }
}
