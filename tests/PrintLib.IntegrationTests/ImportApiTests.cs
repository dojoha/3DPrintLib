using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrintLib.Api.Controllers;
using PrintLib.Application.Import;
using PrintLib.Application.Library;
using PrintLib.TestData;

namespace PrintLib.IntegrationTests;

public sealed class ImportApiTests(ApiFixture api) : IClassFixture<ApiFixture>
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

    private async Task<(HttpClient Client, Guid Id)> NewUserAsync(bool granted)
    {
        using var admin = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        var email = $"{Guid.NewGuid():N}@example.org";
        var created = await admin.PostAsJsonAsync("/api/users", new { email, password = "user-password-123", isAdmin = false }, Ct);
        var id = (await created.Content.ReadFromJsonAsync<UserDto>(Ct))!.Id;
        if (granted)
        {
            (await admin.PutAsJsonAsync($"/api/import/grants/{id}", new { roots = new[] { ApiFixture.ImportRootKey } }, Ct))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        return (await SignInAsync(email, "user-password-123"), id);
    }

    private static async Task<ImportJobSnapshot> RunAsync(HttpClient client, string folder, bool dryRun)
    {
        var response = await client.PostAsJsonAsync(
            "/api/import/jobs", new { rootKey = ApiFixture.ImportRootKey, folder, dryRun }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var job = (await response.Content.ReadFromJsonAsync<ImportJobSnapshot>(Json, Ct))!;

        for (var attempt = 0; attempt < 300; attempt++)
        {
            job = (await client.GetFromJsonAsync<ImportJobSnapshot>($"/api/import/jobs/{job.Id}", Json, Ct))!;
            if (job.State is not (ImportJobState.Queued or ImportJobState.Running))
            {
                return job;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException("The import did not finish.");
    }

    private string Folder(params (string Name, byte[] Content)[] files)
    {
        var folder = Guid.NewGuid().ToString("N");
        foreach (var (name, content) in files)
        {
            var path = Path.Combine(api.ImportPath, folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, content);
        }

        return folder;
    }

    [Fact]
    public async Task PreviewsAndImportsADirectory()
    {
        var (client, _) = await NewUserAsync(granted: true);
        using var user = client;
        var folder = Folder(
            ("teil.stl", TestModels.BinaryStl()),
            ("unter/projekt.3mf", TestModels.ThreeMf()),
            ("lies-mich.txt", "x"u8.ToArray()));

        var preview = await RunAsync(user, folder, dryRun: true);
        var before = (await user.GetFromJsonAsync<FileListDto>("/api/files", Json, Ct))!;
        var import = await RunAsync(user, folder, dryRun: false);
        var after = (await user.GetFromJsonAsync<FileListDto>($"/api/files?root={ApiFixture.ImportRootKey}", Json, Ct))!;
        var again = await RunAsync(user, folder, dryRun: false);

        preview.Imported.Should().Be(2);
        before.Total.Should().Be(0);
        import.State.Should().Be(ImportJobState.Completed);
        import.Imported.Should().Be(2);
        after.Items.Select(f => f.Path).Should().BeEquivalentTo($"{folder}/teil.stl", $"{folder}/unter/projekt.3mf");
        again.Skipped.Should().Be(2);
        (await user.GetByteArrayAsync($"/api/files/{after.Items[0].Id}/content", Ct)).Should().NotBeEmpty();
        (await user.GetFromJsonAsync<string[]>($"/api/library/folders?root={ApiFixture.ImportRootKey}", Ct))
            .Should().Equal(folder, $"{folder}/unter");
        var direct = (await user.GetFromJsonAsync<FileListDto>(
            $"/api/files?root={ApiFixture.ImportRootKey}&folder={folder}&direct=true", Json, Ct))!;
        direct.Items.Select(f => f.Path).Should().Equal($"{folder}/teil.stl");
        (await user.GetFromJsonAsync<FileListDto>($"/api/files?root={ApiFixture.ImportRootKey}&direct=true", Json, Ct))!
            .Total.Should().Be(0);
        (await user.GetFromJsonAsync<FolderSource[]>("/api/library/tree", Ct))!.Select(s => s.Root)
            .Should().Equal("library", ApiFixture.ImportRootKey);
        (await user.GetFromJsonAsync<ImportSourceDto[]>("/api/import/sources", Json, Ct))
            .Should().ContainSingle().Which.RescanEnabled.Should().BeFalse();
    }

    [Fact]
    public async Task RefusesUsersWithoutGrantAndPathsOutsideTheRoot()
    {
        var (stranger, _) = await NewUserAsync(granted: false);
        using var withoutGrant = stranger;
        var (client, id) = await NewUserAsync(granted: true);
        using var user = client;

        var refused = await withoutGrant.PostAsJsonAsync(
            "/api/import/jobs", new { rootKey = ApiFixture.ImportRootKey, folder = "", dryRun = true }, Ct);
        var escaped = await user.PostAsJsonAsync(
            "/api/import/jobs", new { rootKey = ApiFixture.ImportRootKey, folder = "../library", dryRun = true }, Ct);
        var ownGrant = await user.PutAsJsonAsync($"/api/import/grants/{id}", new { roots = Array.Empty<string>() }, Ct);

        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        escaped.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        ownGrant.StatusCode.Should().Be(HttpStatusCode.Forbidden, "only administrators manage grants");
        (await withoutGrant.GetFromJsonAsync<ImportRootDto[]>("/api/import/roots", Ct))!.Select(r => r.Key).Should().Equal(["library"], "the model folder is open to everybody");
    }
}
