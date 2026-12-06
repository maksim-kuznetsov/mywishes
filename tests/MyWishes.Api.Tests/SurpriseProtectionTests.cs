using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class SurpriseProtectionTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private sealed record Seed(HttpClient Owner, string ListId, string Slug, string ItemId);

    private static async Task<Seed> SeedAsync(MyWishesApiFactory factory)
    {
        var owner = await factory.CreateAuthenticatedClientAsync();
        var list = await (await owner.PostJsonAsync("/api/wishlists", new
        {
            title = "Birthday",
            description = (string?)null,
            occasionType = "Birthday",
            birthdayDate = "2099-05-14",
            visibility = "Unlisted",
            themePreset = "minimalism",
        })).ReadJsonAsync();
        var listId = list.GetProperty("id").GetString()!;
        var slug = list.GetProperty("slug").GetString()!;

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

        return new Seed(owner, listId, slug, item.GetProperty("id").GetString()!);
    }

    private static async Task SetHiddenAsync(Seed seed, bool hidden)
    {
        var response = await seed.Owner.PutJsonAsync($"/api/wishlists/{seed.ListId}", new
        {
            title = "Birthday",
            description = (string?)null,
            occasionType = "Birthday",
            birthdayDate = "2099-05-14",
            visibility = "Unlisted",
            themePreset = "minimalism",
            hideReservationsFromOwner = hidden,
        });
        response.EnsureSuccessStatusCode();
    }

    private static Task<HttpResponseMessage> ReserveAsync(MyWishesApiFactory factory, string itemId, string name, string note) =>
        factory.CreateApiClient().PostJsonAsync($"/api/public/items/{itemId}/reservations",
            new { name, email = (string?)null, note });

    [Fact]
    public async Task Owner_does_not_see_reservations_when_hidden()
    {
        var seed = await SeedAsync(factory);
        var reserved = await ReserveAsync(factory, seed.ItemId, "Alice", "note");
        Assert.Equal(HttpStatusCode.Created, reserved.StatusCode);

        var detail = await (await seed.Owner.GetAsync($"/api/wishlists/{seed.ListId}")).ReadJsonAsync();
        Assert.Equal(0, detail.GetProperty("reservedCount").GetInt32());
        Assert.False(detail.GetProperty("items")[0].GetProperty("isReserved").GetBoolean());

        var list = await (await seed.Owner.GetAsync("/api/wishlists")).ReadJsonAsync();
        Assert.Equal(0, list[0].GetProperty("reservedCount").GetInt32());
    }

    [Fact]
    public async Task Owner_sees_count_but_never_name_when_visible()
    {
        var seed = await SeedAsync(factory);
        await SetHiddenAsync(seed, hidden: false);
        var reserved = await ReserveAsync(factory, seed.ItemId, "SecretSanta", "shh-secret-note");
        Assert.Equal(HttpStatusCode.Created, reserved.StatusCode);

        var detailResponse = await seed.Owner.GetAsync($"/api/wishlists/{seed.ListId}");
        var detailBody = await detailResponse.Content.ReadAsStringAsync();
        var detail = await detailResponse.ReadJsonAsync();
        Assert.Equal(1, detail.GetProperty("reservedCount").GetInt32());
        Assert.True(detail.GetProperty("items")[0].GetProperty("isReserved").GetBoolean());

        var itemsBody = await (await seed.Owner.GetAsync($"/api/wishlists/{seed.ListId}/items")).Content.ReadAsStringAsync();
        var listBody = await (await seed.Owner.GetAsync("/api/wishlists")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("SecretSanta", detailBody);
        Assert.DoesNotContain("shh-secret-note", detailBody);
        Assert.DoesNotContain("SecretSanta", itemsBody);
        Assert.DoesNotContain("shh-secret-note", itemsBody);
        Assert.DoesNotContain("SecretSanta", listBody);
    }

    [Fact]
    public async Task Guest_still_sees_occupancy()
    {
        var seed = await SeedAsync(factory);
        await ReserveAsync(factory, seed.ItemId, "Alice", "note");

        var publicPage = await (await factory.CreateApiClient().GetAsync($"/api/public/wishlists/{seed.Slug}")).ReadJsonAsync();
        Assert.True(publicPage.GetProperty("items")[0].GetProperty("isReserved").GetBoolean());
    }
}
