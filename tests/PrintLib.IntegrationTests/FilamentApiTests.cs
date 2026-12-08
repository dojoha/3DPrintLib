using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrintLib.Api.Controllers;

namespace PrintLib.IntegrationTests;

public sealed class FilamentApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SignInAsync(string email, string password)
    {
        var client = api.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);
        var session = await response.Content.ReadFromJsonAsync<SessionDto>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.AccessToken);
        return client;
    }

    private async Task<HttpClient> NewUserAsync()
    {
        using var admin = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        var email = $"{Guid.NewGuid():N}@example.org";
        await admin.PostAsJsonAsync("/api/users", new { email, password = "user-password-123", isAdmin = false }, Ct);
        return await SignInAsync(email, "user-password-123");
    }

    private static async Task<StockDto> StockAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<StockDto>("/api/filaments", Json, Ct))!;

    [Fact]
    public async Task ManagesSpoolsPhotosAndStock()
    {
        using var user = await NewUserAsync();
        using var other = await NewUserAsync();
        var spool = new { diameterMm = 1.75, weightGrams = 1000, priceAmount = 19.99, priceUnit = "Spool", purchasedOn = "2026-11-03" };

        var created = await user.PostAsJsonAsync(
            "/api/filaments",
            new { filament = new { material = "PLA", colorName = "Blau", colorHex = "#0000FF" }, spools = new { spool, count = 2 } },
            Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var first = (await StockAsync(user)).Filaments[0].Spools[0];

        (await user.PostAsJsonAsync($"/api/filaments/spools/{first.Id}/correction", new { remainingGrams = 100 }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var photo = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2]);
        photo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        (await user.PutAsync(new Uri($"/api/filaments/spools/{first.Id}/photo", UriKind.Relative), photo, Ct))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.PutAsJsonAsync("/api/filaments/settings", new { lowStockGrams = 1200 }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var stock = await StockAsync(user);
        stock.Filaments.Should().ContainSingle().Which.RemainingGrams.Should().Be(1100);
        stock.Filaments[0].IsLow.Should().BeTrue();
        stock.Filaments[0].Spools.Single(s => s.Id == first.Id).PhotoVersion.Should().NotBeNull();
        (await user.GetByteArrayAsync($"/api/filaments/spools/{first.Id}/photo", Ct)).Should().HaveCount(6);
        (await user.GetFromJsonAsync<BookingDto[]>($"/api/filaments/spools/{first.Id}/bookings", Ct)).Should().HaveCount(2);

        (await other.GetAsync(new Uri($"/api/filaments/spools/{first.Id}/photo", UriKind.Relative), Ct))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await StockAsync(other)).Filaments.Should().BeEmpty();

        (await user.DeleteAsync(new Uri($"/api/filaments/spools/{first.Id}", UriKind.Relative), Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StockAsync(user)).Filaments[0].Spools.Should().ContainSingle();
    }
}
