using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PrintLib.Api.Controllers;
using PrintLib.TestData;

namespace PrintLib.IntegrationTests;

public sealed class ArchiveApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> NewUserAsync()
    {
        using var admin = await SignInAsync(ApiFixture.AdminEmail, ApiFixture.AdminPassword);
        var email = $"{Guid.NewGuid():N}@example.org";
        var created = await admin.PostAsJsonAsync("/api/users", new { email, password = "user-password-123", isAdmin = false }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        return await SignInAsync(email, "user-password-123");
    }

    private async Task<HttpClient> SignInAsync(string email, string password)
    {
        var client = api.Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);
        var session = await response.Content.ReadFromJsonAsync<SessionDto>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.AccessToken);
        return client;
    }

    private static byte[] Zip(params (string Name, byte[] Content)[] files)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(content);
            }
        }

        return buffer.ToArray();
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, byte[] archive, string name)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(archive), "file", name } };
        return await client.PostAsync(new Uri("/api/archives", UriKind.Relative), form, Ct);
    }

    /// <summary>Waits until the worker has unpacked the archive.</summary>
    private static async Task<JsonElement> FinishedAsync(HttpClient client, HttpResponseMessage accepted)
    {
        accepted.StatusCode.Should().Be(HttpStatusCode.Accepted, await accepted.Content.ReadAsStringAsync(Ct));
        var id = (await accepted.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var job = await client.GetFromJsonAsync<JsonElement>($"/api/archives/jobs/{id}", Ct);
            if (job.GetProperty("state").GetString() is not ("Queued" or "Running"))
            {
                return job;
            }

            await Task.Delay(200, Ct);
        }

        throw new TimeoutException("The archive was not unpacked in time.");
    }

    [Fact]
    public async Task AnArchiveOfModelsBecomesAFolderNamedLikeIt()
    {
        using var client = await NewUserAsync();
        var archive = Zip(("Drachen/kopf.stl", TestModels.AsciiStl()), ("Drachen/Teile/schwanz.stl", TestModels.BinaryStl("tail")));

        var job = await FinishedAsync(client, await PostAsync(client, archive, "Drachen.zip"));

        job.GetProperty("state").GetString().Should().Be("Completed");
        job.GetProperty("target").GetString().Should().Be("Folder");
        job.GetProperty("targetName").GetString().Should().Be("Drachen");
        job.GetProperty("imported").GetInt32().Should().Be(2);

        var files = await client.GetFromJsonAsync<JsonElement>("/api/files?folder=Drachen", Ct);
        files.GetProperty("total").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task ASecondArchiveOfTheSameNameGetsANumberedFolder()
    {
        using var client = await NewUserAsync();
        var archive = Zip(("a.stl", TestModels.AsciiStl()));
        await FinishedAsync(client, await PostAsync(client, archive, "Doppelt.zip"));

        var job = await FinishedAsync(client, await PostAsync(client, Zip(("b.stl", TestModels.BinaryStl("x"))), "Doppelt.zip"));

        job.GetProperty("targetName").GetString().Should().Be("Doppelt (2)");
    }

    [Fact]
    public async Task AnArchiveWithOtherFilesBecomesAProject()
    {
        using var client = await NewUserAsync();
        var archive = Zip(
            ("Vase/vase.stl", TestModels.AsciiStl()),
            ("Vase/Anleitung/readme.txt", "Hallo"u8.ToArray()));

        var job = await FinishedAsync(client, await PostAsync(client, archive, "Vase.zip"));

        job.GetProperty("state").GetString().Should().Be("Completed");
        job.GetProperty("target").GetString().Should().Be("Project");
        job.GetProperty("imported").GetInt32().Should().Be(2);
        var projectId = job.GetProperty("projectId").GetGuid();
        var projects = await client.GetFromJsonAsync<JsonElement>("/api/projects", Ct);
        projects.EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).Should().Contain(projectId);
    }

    [Fact]
    public async Task PathsOutsideTheTargetAreNotUnpacked()
    {
        using var client = await NewUserAsync();
        var archive = Zip(("../boese.stl", TestModels.AsciiStl()), ("gut.stl", TestModels.BinaryStl("ok")));

        var job = await FinishedAsync(client, await PostAsync(client, archive, "Pfade.zip"));

        job.GetProperty("imported").GetInt32().Should().Be(1);
        job.GetProperty("failed").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task OtherFormatsAreRefused()
    {
        using var client = await NewUserAsync();

        var response = await PostAsync(client, [1, 2, 3], "x.tar");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ABrokenArchiveFailsTheJob()
    {
        using var client = await NewUserAsync();

        var job = await FinishedAsync(client, await PostAsync(client, [1, 2, 3, 4], "kaputt.zip"));

        job.GetProperty("state").GetString().Should().Be("Failed");
        job.GetProperty("error").GetProperty("code").GetString().Should().Be("archiveUnreadable");
    }

    [Fact]
    public async Task AJobBelongsToItsOwner()
    {
        using var owner = await NewUserAsync();
        using var other = await NewUserAsync();
        var accepted = await PostAsync(owner, Zip(("a.stl", TestModels.AsciiStl())), "Mein.zip");
        var id = (await accepted.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        var response = await other.GetAsync(new Uri($"/api/archives/jobs/{id}", UriKind.Relative), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
