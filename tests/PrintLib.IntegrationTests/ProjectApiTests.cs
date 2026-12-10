using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrintLib.Api.Controllers;
using PrintLib.Application.Library;
using PrintLib.Application.Projects;
using PrintLib.TestData;

namespace PrintLib.IntegrationTests;

public sealed class ProjectApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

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

    private static async Task<ProjectDto> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/projects", new { name }, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ProjectDto>(Json, Ct))!;
    }

    private static async Task<UploadedProjectFileDto> UploadAsync(
        HttpClient client, Guid project, byte[] content, string name, string folder = "")
    {
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(content), "file", name },
            { new StringContent(folder), "folder" },
        };
        var response = await client.PostAsync(new Uri($"/api/projects/{project}/files", UriKind.Relative), form, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<UploadedProjectFileDto>(Json, Ct))!;
    }

    private static async Task<FolderListingDto> ListAsync(HttpClient client, Guid project, string folder = "") =>
        (await client.GetFromJsonAsync<FolderListingDto>($"/api/projects/{project}/folder?path={Uri.EscapeDataString(folder)}", Json, Ct))!;

    private static async Task<FileListDto> SearchAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<FileListDto>($"/api/files?{query}", Json, Ct))!;

    [Fact]
    public async Task FoldersAndFilesOfAnyTypeCanBeCreatedAndListed()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Drache");

        (await client.PostAsJsonAsync($"/api/projects/{project.Id}/folders", new { path = "Teile/Flügel" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync($"/api/projects/{project.Id}/folders", new { path = "Teile/Flügel" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("Anleitung"), "Anleitung.pdf");
        var note = await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("Hallo"), "notiz.txt", "Teile");
        var same = await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("Zwei"), "NOTIZ.txt", "Teile");

        same.File.Name.Should().Be("NOTIZ (2).txt", "equal names are numbered");
        note.Model.Should().BeNull();
        var top = await ListAsync(client, project.Id);
        top.Folders.Select(f => (f.Name, f.Files)).Should().Equal(("Teile", 2));
        top.Files.Select(f => f.Name).Should().Equal("Anleitung.pdf");
        var teile = await ListAsync(client, project.Id, "Teile");
        teile.Folders.Select(f => f.Name).Should().Equal("Flügel");
        teile.Files.Should().HaveCount(2);
        (await client.GetAsync($"/api/projects/{project.Id}/folder?path=Gibts/nicht", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var download = await client.GetAsync($"/api/projects/{project.Id}/files/{note.File.Id}/content", Ct);
        (await download.Content.ReadAsStringAsync(Ct)).Should().Be("Hallo");
        download.Content.Headers.ContentType!.MediaType.Should().Be("application/octet-stream");
    }

    [Fact]
    public async Task ErrorsCarryACodeAndValuesForTheClient()
    {
        using var client = await NewUserAsync();

        var missing = await client.GetAsync($"/api/projects/{Guid.NewGuid()}", Ct);
        var problem = await missing.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("code").GetString().Should().Be("projectNotFound");
        problem.GetProperty("detail").GetString().Should().NotBeNullOrEmpty("the German text stays as fallback");

        var tooLong = await client.PostAsJsonAsync("/api/projects", new { name = new string('x', 500) }, Ct);
        var invalid = await tooLong.Content.ReadFromJsonAsync<JsonElement>(Ct);
        invalid.GetProperty("code").GetString().Should().Be("MaximumLengthValidator");
        invalid.GetProperty("args").GetProperty("maxLength").GetInt32().Should().BePositive();
    }

    [Fact]
    public async Task ARelativePathAsFileNameIsReducedToTheName()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Ordnerupload");

        // Browsers send the relative path of a folder upload as the file name.
        var uploaded = await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("x"), "Artemis II - Orion/files/Info.txt", "files");

        uploaded.File.Name.Should().Be("Info.txt");
        (await ListAsync(client, project.Id, "files")).Files.Select(f => f.Name).Should().Equal("Info.txt");
    }

    [Fact]
    public async Task ModelsAppearInTheLibraryButNotInItsFolders()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Vase");
        var uploaded = await UploadAsync(client, project.Id, TestModels.BinaryStl(), "vase.stl", "Teile");
        await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("Text"), "info.txt");

        uploaded.Model.Should().NotBeNull();
        var all = await SearchAsync(client);
        all.Items.Should().ContainSingle().Which.Path.Should().Be("Projekt: Vase");
        (await SearchAsync(client, "root=library")).Total.Should().Be(0, "browsing a library folder hides project models");
        var tree = await client.GetFromJsonAsync<List<FolderSource>>("/api/library/tree", Json, Ct);
        tree!.Single().Folders.Should().BeEmpty();

        var detail = await client.GetFromJsonAsync<FileDetailDto>($"/api/files/{uploaded.Model!.Id}", Json, Ct);
        detail!.Project.Should().NotBeNull();
        detail.Project!.Folder.Should().Be("Teile");
        (await client.DeleteAsync($"/api/files/{uploaded.Model.Id}?deleteFile=false", Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"/api/files/{uploaded.Model.Id}/content", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        // The library entry can get a category and tags like any other.
        var edit = new { name = "Vase", description = "", notes = "", tags = new[] { "Deko" }, links = Array.Empty<string>(), printSettings = new { } };
        (await client.PutAsJsonAsync($"/api/files/{uploaded.Model.Id}", edit, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SearchAsync(client, "tags=Deko")).Total.Should().Be(1);
    }

    [Fact]
    public async Task FilesAndFoldersCanBeRenamedAndMoved()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Box");
        var file = await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("A"), "a.txt", "Alt/Unter");
        await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("B"), "b.txt");

        (await client.PutAsJsonAsync($"/api/projects/{project.Id}/folders", new { path = "Alt", newPath = "Neu/Alt2" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var moved = await ListAsync(client, project.Id, "Neu/Alt2/Unter");
        moved.Files.Single().Name.Should().Be("a.txt");
        (await client.PutAsJsonAsync($"/api/projects/{project.Id}/folders", new { path = "Neu", newPath = "Neu/Alt2/Tief" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "a folder cannot move into itself");

        (await client.PutAsJsonAsync($"/api/projects/{project.Id}/files/{file.File.Id}", new { folder = "", name = "C" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent, "the extension is kept");
        var top = await ListAsync(client, project.Id);
        top.Files.Select(f => f.Name).Should().Equal("b.txt", "C.txt");
        (await client.PutAsJsonAsync($"/api/projects/{project.Id}/files/{file.File.Id}", new { name = "b.txt" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletedFilesGoToTheTrashAndCanComeBack()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Papier");
        var model = await UploadAsync(client, project.Id, TestModels.BinaryStl(), "teil.stl", "Ordner");
        var text = await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("x"), "x.txt", "Ordner");

        var removed = await client.DeleteAsync($"/api/projects/{project.Id}/folders?path=Ordner", Ct);
        (await removed.Content.ReadFromJsonAsync<RemovedDto>(Json, Ct))!.Files.Should().Be(2);
        (await SearchAsync(client)).Total.Should().Be(0, "the model left the library with the trash");
        (await ListAsync(client, project.Id)).Folders.Should().BeEmpty();
        var trash = await client.GetFromJsonAsync<List<ProjectFileDto>>($"/api/projects/{project.Id}/trash", Json, Ct);
        trash!.Select(f => f.Name).Should().BeEquivalentTo("teil.stl", "x.txt");

        (await client.PostAsync($"/api/projects/{project.Id}/trash/{model.File.Id}/restore", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(client, project.Id, "Ordner")).Files.Select(f => f.Name).Should().Equal("teil.stl");
        (await SearchAsync(client)).Total.Should().Be(1, "the model is back in the library");

        (await client.DeleteAsync($"/api/projects/{project.Id}/trash/{text.File.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var empty = await client.DeleteAsync($"/api/projects/{project.Id}/trash", Ct);
        (await empty.Content.ReadFromJsonAsync<RemovedDto>(Json, Ct))!.Files.Should().Be(0);
        (await client.DeleteAsync($"/api/projects/{project.Id}/trash/{text.File.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AProjectCanBeDownloadedAsZipWithItsFolders()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Zip");
        await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("1"), "a.txt");
        await UploadAsync(client, project.Id, TestModels.BinaryStl(), "b.stl", "Teile/Neu");
        await UploadAsync(client, project.Id, Encoding.UTF8.GetBytes("3"), "c.txt", "Teile");

        var prepared = await client.PostAsJsonAsync($"/api/projects/{project.Id}/archive", new { }, Ct);
        var archive = (await prepared.Content.ReadFromJsonAsync<ArchiveDto>(Json, Ct))!;
        using var anonymous = api.Factory.CreateClient();
        using var zip = new ZipArchive(await (await anonymous.GetAsync(new Uri(archive.Path, UriKind.Relative), Ct)).Content.ReadAsStreamAsync(Ct));
        zip.Entries.Select(e => e.FullName).Should().Equal("a.txt", "Teile/c.txt", "Teile/Neu/b.stl");

        var folder = await client.PostAsJsonAsync($"/api/projects/{project.Id}/archive", new { folder = "Teile" }, Ct);
        var inner = (await folder.Content.ReadFromJsonAsync<ArchiveDto>(Json, Ct))!;
        using var innerZip = new ZipArchive(await (await anonymous.GetAsync(new Uri(inner.Path, UriKind.Relative), Ct)).Content.ReadAsStreamAsync(Ct));
        innerZip.Entries.Select(e => e.FullName).Should().Equal("c.txt", "Neu/b.stl");
    }

    [Fact]
    public async Task ProjectDataCoverAndDeletionWork()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Alles");
        (await client.PostAsJsonAsync("/api/projects", new { name = "alles" }, Ct)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var created = await client.PostAsJsonAsync("/api/library/categories", new { name = "Spiele" }, Ct);
        var category = (await created.Content.ReadFromJsonAsync<CategoryDto>(Ct))!;
        var model = await UploadAsync(client, project.Id, TestModels.BinaryStl(), "teil.stl");

        var update = new
        {
            name = "Alles neu",
            description = "Beschreibung",
            notes = "Notizen",
            categoryId = category.Id,
            tags = new[] { "Drache", "Groß" },
            links = new[] { new { title = "Quelle", url = "https://www.printables.com/model/1" } },
            coverFileId = model.File.Id,
        };
        var response = await client.PutAsJsonAsync($"/api/projects/{project.Id}", update, Ct);
        var saved = (await response.Content.ReadFromJsonAsync<ProjectDto>(Json, Ct))!;
        saved.Name.Should().Be("Alles neu");
        saved.CategoryName.Should().Be("Spiele");
        saved.Tags.Should().Equal("Drache", "Groß");
        (await client.PutAsJsonAsync($"/api/projects/{project.Id}", update with { coverFileId = Guid.NewGuid() }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Without a preview image there is no cover; the model has one only if the parser drew it.
        var cover = await client.GetAsync($"/api/projects/{project.Id}/cover", Ct);
        cover.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound);

        (await client.DeleteAsync($"/api/projects/{project.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SearchAsync(client)).Total.Should().Be(0, "its models left the library");
        (await client.GetAsync($"/api/projects/{project.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetFromJsonAsync<List<ProjectDto>>("/api/projects", Json, Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task LibraryModelsMoveIntoAProjectWithTheirEntry()
    {
        using var client = await NewUserAsync();
        var project = await CreateAsync(client, "Sammlung");
        using var form = new MultipartFormDataContent { { new ByteArrayContent(TestModels.BinaryStl()), "file", "alt.stl" } };
        var upload = await client.PostAsync(new Uri("/api/files", UriKind.Relative), form, Ct);
        upload.StatusCode.Should().Be(HttpStatusCode.Created, await upload.Content.ReadAsStringAsync(Ct));
        var entry = (await upload.Content.ReadFromJsonAsync<UploadResultDto>(Json, Ct))!.File!;

        var added = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/library-files", new { ids = new[] { entry.Id, Guid.NewGuid() }, folder = "Teile/Alt" }, Ct);
        added.StatusCode.Should().Be(HttpStatusCode.OK, await added.Content.ReadAsStringAsync(Ct));
        (await added.Content.ReadFromJsonAsync<AddedFromLibrary>(Json, Ct)).Should().Be(new AddedFromLibrary(1, 1));

        var listing = await ListAsync(client, project.Id, "Teile/Alt");
        var file = listing.Files.Should().ContainSingle().Subject;
        file.Name.Should().Be("alt.stl");
        file.ModelId.Should().Be(entry.Id, "the library entry became the model of the project");
        (await client.GetAsync($"/api/projects/{project.Id}/files/{file.Id}/content", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/files/{entry.Id}/content", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SearchAsync(client)).Total.Should().Be(1);

        // Already part of a project: nothing happens a second time.
        var again = await client.PostAsJsonAsync($"/api/projects/{project.Id}/library-files", new { ids = new[] { entry.Id } }, Ct);
        (await again.Content.ReadFromJsonAsync<AddedFromLibrary>(Json, Ct)).Should().Be(new AddedFromLibrary(0, 1));
    }

    [Fact]
    public async Task ProjectsBelongToTheirOwner()
    {
        using var owner = await NewUserAsync();
        using var other = await NewUserAsync();
        var project = await CreateAsync(owner, "Privat");
        var file = await UploadAsync(owner, project.Id, Encoding.UTF8.GetBytes("geheim"), "g.txt");

        (await other.GetAsync($"/api/projects/{project.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await other.GetAsync($"/api/projects/{project.Id}/files/{file.File.Id}/content", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await other.DeleteAsync($"/api/projects/{project.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await other.GetFromJsonAsync<List<ProjectDto>>("/api/projects", Json, Ct)).Should().BeEmpty();
    }
}
