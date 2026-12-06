using System.Net;
using MyWishes.Api.Tests.Infrastructure;

namespace MyWishes.Api.Tests;

public class ReservationEndpointsTests(MyWishesApiFactory factory) : IClassFixture<MyWishesApiFactory>
{
    private sealed record Seed(string ItemId, string ListId, string Slug, HttpClient Owner);

    private static object Reservation(string name, string? note = null) => new
    {
        name,
        email = (string?)null,
        note,
    };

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

        return new Seed(item.GetProperty("id").GetString()!, listId, slug, owner);
    }

    [Fact]
    public async Task Reserve_returns_manage_token_and_details()
    {
        var seed = await SeedAsync(factory);
        var guest = factory.CreateApiClient();

        var response = await guest.PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            Reservation("Alice"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var token = (await response.ReadJsonAsync()).GetProperty("manageToken").GetString();
        Assert.Equal(64, token!.Length);

        var detail = await (await guest.GetAsync($"/api/public/reservations/{token}")).ReadJsonAsync();
        Assert.Equal("Reserved", detail.GetProperty("status").GetString());
        Assert.Equal("Alice", detail.GetProperty("reserverName").GetString());
        Assert.Equal("Gift", detail.GetProperty("itemTitle").GetString());
    }

    [Fact]
    public async Task Second_reservation_on_same_item_conflicts()
    {
        var seed = await SeedAsync(factory);
        var guest = factory.CreateApiClient();

        var first = await guest.PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            Reservation("Alice"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await guest.PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            Reservation("Bob"));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("already_reserved", (await second.ReadJsonAsync()).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Purchased_then_cancel_flow()
    {
        var seed = await SeedAsync(factory);
        var guest = factory.CreateApiClient();

        var created = await (await guest.PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            Reservation("Alice"))).ReadJsonAsync();
        var token = created.GetProperty("manageToken").GetString();

        var patch = await guest.PatchJsonAsync($"/api/public/reservations/{token}", new { status = "Purchased" });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal("Purchased", (await patch.ReadJsonAsync()).GetProperty("status").GetString());

        var delete = await guest.DeleteWithCsrfAsync($"/api/public/reservations/{token}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/public/reservations/{token}")).StatusCode);
    }

    [Fact]
    public async Task Reservation_on_unknown_item_is_not_found()
    {
        var guest = factory.CreateApiClient();

        var response = await guest.PostJsonAsync(
            $"/api/public/items/{Guid.NewGuid()}/reservations",
            Reservation("Alice"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Owner_sees_count_but_never_who_reserved()
    {
        var seed = await SeedAsync(factory);
        var guest = factory.CreateApiClient();

        // Владелец разрешил видеть количество (скрытие выключено).
        var update = await seed.Owner.PutJsonAsync($"/api/wishlists/{seed.ListId}", new
        {
            title = "Birthday",
            description = (string?)null,
            occasionType = "Birthday",
            birthdayDate = "2099-05-14",
            visibility = "Unlisted",
            themePreset = "minimalism",
            hideReservationsFromOwner = false,
        });
        update.EnsureSuccessStatusCode();

        await guest.PostJsonAsync(
            $"/api/public/items/{seed.ItemId}/reservations",
            Reservation("SecretSanta", "shh-secret-note"));

        var publicResponse = await guest.GetAsync($"/api/public/wishlists/{seed.Slug}");
        var publicJson = await publicResponse.ReadJsonAsync();
        Assert.True(publicJson.GetProperty("items")[0].GetProperty("isReserved").GetBoolean());

        var ownerResponse = await seed.Owner.GetAsync($"/api/wishlists/{seed.ListId}");
        var ownerBody = await ownerResponse.Content.ReadAsStringAsync();
        Assert.Equal(1, (await ownerResponse.ReadJsonAsync()).GetProperty("reservedCount").GetInt32());

        // Защита сюрприза: ни имени, ни заметки дарителя в ответах владельцу.
        Assert.DoesNotContain("SecretSanta", ownerBody);
        Assert.DoesNotContain("shh-secret-note", ownerBody);
    }
}
