using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PrintLib.Api.Controllers;

namespace PrintLib.IntegrationTests;

public sealed class AuthApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SignInAsync(string email, string password)
    {
        var client = api.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Authorize(client, (await response.Content.ReadFromJsonAsync<SessionDto>(Ct))!);
        return client;
    }

    private static void Authorize(HttpClient client, SessionDto session) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

    private static async Task<UserDto> CreateUserAsync(HttpClient admin, string email)
    {
        var response = await admin.PostAsJsonAsync("/api/users", new { email, password = "user-password-123", isAdmin = false }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<UserDto>(Ct))!;
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, HttpMethod method, string path)
    {
        using var request = new HttpRequestMessage(method, path);
        using var response = await client.SendAsync(request, Ct);
        return response.StatusCode;
    }

    [Fact]
    public async Task ApiNeedsASignIn()
    {
        using var client = api.Factory.CreateClient();

        (await StatusAsync(client, HttpMethod.Get, "/api/users")).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RegistrationIsClosed()
    {
        using var client = api.Factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = "x@example.org", password = "long-enough-password" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task RefreshCookieRenewsTheSessionAndLogoutEndsIt()
    {
        using var client = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);

        (await StatusAsync(client, HttpMethod.Post, "/api/auth/refresh")).Should().Be(HttpStatusCode.OK);
        (await StatusAsync(client, HttpMethod.Post, "/api/auth/logout")).Should().Be(HttpStatusCode.NoContent);
        (await StatusAsync(client, HttpMethod.Post, "/api/auth/refresh")).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OrdinaryUsersCannotManageUsers()
    {
        using var admin = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        await CreateUserAsync(admin, "plain@example.org");
        using var user = await SignInAsync("plain@example.org", "user-password-123");

        (await StatusAsync(user, HttpMethod.Get, "/api/users")).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task LockingAUserInvalidatesTheirTokenAtOnce()
    {
        using var admin = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        var account = await CreateUserAsync(admin, "locked@example.org");
        using var user = await SignInAsync("locked@example.org", "user-password-123");

        var update = await admin.PutAsJsonAsync($"/api/users/{account.Id}", new { isAdmin = false, isDisabled = true }, Ct);

        update.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StatusAsync(user, HttpMethod.Get, "/api/users")).Should().Be(HttpStatusCode.Unauthorized);
        (await StatusAsync(user, HttpMethod.Post, "/api/auth/refresh")).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ChangingThePasswordIssuesAWorkingSession()
    {
        using var admin = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        await CreateUserAsync(admin, "change@example.org");
        using var user = await SignInAsync("change@example.org", "user-password-123");

        var response = await user.PostAsJsonAsync(
            "/api/auth/change-password", new { currentPassword = "user-password-123", newPassword = "another-password-456" }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Authorize(user, (await response.Content.ReadFromJsonAsync<SessionDto>(Ct))!);
        (await StatusAsync(user, HttpMethod.Post, "/api/auth/refresh")).Should().Be(HttpStatusCode.OK);
        using var again = await SignInAsync("change@example.org", "another-password-456");
    }
}
