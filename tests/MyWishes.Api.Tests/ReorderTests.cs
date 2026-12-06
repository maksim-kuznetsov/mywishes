using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class ReorderTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private sealed record Seed(HttpClient Owner, string ListId, string A, string B, string C);

    private static async Task<string> CreateItemAsync(HttpClient owner, string listId, string title)
    {
        var item = await (await owner.PostJsonAsync($"/api/wishlists/{listId}/items", new
        {
            title,
            description = (string?)null,
            url = (string?)null,
            imageUrl = (string?)null,
            price = 10m,
            currency = "RUB",
            priority = "High",
        })).ReadJsonAsync();
        return item.GetProperty("id").GetString()!;
    }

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
        var listId = list.GetProperty("id").GetString()!;

        var a = await CreateItemAsync(owner, listId, "A");
        var b = await CreateItemAsync(owner, listId, "B");
        var c = await CreateItemAsync(owner, listId, "C");
        return new Seed(owner, listId, a, b, c);
    }

    [Fact]
    public async Task Duplicate_ids_are_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PutJsonAsync(
            $"/api/wishlists/{seed.ListId}/items/order", new { itemIds = new[] { seed.A, seed.A } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "validation_failed",
            (await response.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Empty_ids_are_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PutJsonAsync(
            $"/api/wishlists/{seed.ListId}/items/order", new { itemIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Foreign_id_is_rejected()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PutJsonAsync(
            $"/api/wishlists/{seed.ListId}/items/order",
            new { itemIds = new[] { seed.A, Guid.NewGuid().ToString() } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Order_is_applied_and_deterministic()
    {
        var seed = await SeedAsync(factory);

        var response = await seed.Owner.PutJsonAsync(
            $"/api/wishlists/{seed.ListId}/items/order",
            new { itemIds = new[] { seed.C, seed.A, seed.B } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var returned = await response.ReadJsonAsync();
        var ids = returned.EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToArray();
        Assert.Equal(new[] { seed.C, seed.A, seed.B }, ids);
        var orders = returned.EnumerateArray().Select(e => e.GetProperty("sortOrder").GetInt32()).ToArray();
        Assert.Equal(new[] { 0, 1, 2 }, orders);

        var listItems = await (await seed.Owner.GetAsync(
            $"/api/wishlists/{seed.ListId}/items")).ReadJsonAsync();
        var reread = listItems.EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToArray();
        Assert.Equal(new[] { seed.C, seed.A, seed.B }, reread);
    }
}
