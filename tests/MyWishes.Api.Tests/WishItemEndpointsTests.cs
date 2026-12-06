using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class WishItemEndpointsTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private sealed record Seed(HttpClient Owner, string ListId, string ItemId);

    private static async Task<Seed> SeedAsync(MyWishesApiFactory factory, bool hidden)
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
        var listId = list.GetProperty("id").GetString()!;
        var item = await (await owner.PostJsonAsync($"/api/wishlists/{listId}/items", new
        {
            title = "Gift",
            description = (string?)null,
            url = (string?)null,
            imageUrl = (string?)null,
            price = 100m,
            currency = "RUB",
            priority = "High",
        })).ReadJsonAsync();
        var itemId = item.GetProperty("id").GetString()!;

        if (!hidden)
        {
            var update = await owner.PutJsonAsync($"/api/wishlists/{listId}", new
            {
                title = "List",
                description = (string?)null,
                occasionType = "Birthday",
                birthdayDate = "2099-05-14",
                visibility = "Unlisted",
                themePreset = "minimalism",
                hideReservationsFromOwner = false,
            });
            update.EnsureSuccessStatusCode();
        }

        return new Seed(owner, listId, itemId);
    }

    private static object ItemPayload(string title = "Gift") => new
    {
        title,
        description = (string?)null,
        url = (string?)null,
        imageUrl = (string?)null,
        price = 100m,
        currency = "RUB",
        priority = "High",
    };

    [Fact]
    public async Task Put_returns_real_isReserved_when_not_hidden()
    {
        var seed = await SeedAsync(factory, hidden: false);
        var reserve = await factory.CreateApiClient().PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            new { name = "Alice", email = (string?)null, note = (string?)null });
        Assert.Equal(HttpStatusCode.Created, reserve.StatusCode);

        var response = await seed.Owner.PutJsonAsync($"/api/items/{seed.ItemId}", ItemPayload());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("isReserved").GetBoolean());
    }

    [Fact]
    public async Task Put_returns_masked_isReserved_when_hidden()
    {
        var seed = await SeedAsync(factory, hidden: true);
        var reserve = await factory.CreateApiClient().PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            new { name = "Alice", email = (string?)null, note = (string?)null });
        Assert.Equal(HttpStatusCode.Created, reserve.StatusCode);

        var response = await seed.Owner.PutJsonAsync($"/api/items/{seed.ItemId}", ItemPayload());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await response.ReadJsonAsync()).GetProperty("isReserved").GetBoolean());
    }

    [Fact]
    public async Task Stranger_cannot_update_or_delete_item()
    {
        var seed = await SeedAsync(factory, hidden: false);
        var stranger = await factory.CreateAuthenticatedClientAsync();

        var put = await stranger.PutJsonAsync($"/api/items/{seed.ItemId}", ItemPayload("hacked"));
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);

        var delete = await stranger.DeleteWithCsrfAsync($"/api/items/{seed.ItemId}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }
}
