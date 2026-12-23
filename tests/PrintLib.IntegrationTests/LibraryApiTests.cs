using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrintLib.Api.Controllers;
using PrintLib.Application.Printing;
using PrintLib.Domain.Library;
using PrintLib.TestData;

namespace PrintLib.IntegrationTests;

public sealed class LibraryApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Every test works with its own user, so the tests do not see each other's files.</summary>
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

    private static async Task<(HttpStatusCode Status, UploadResultDto Result)> UploadAsync(
        HttpClient client, byte[] content, string name, string folder = "", bool allowDuplicate = false)
    {
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(content), "file", name },
            { new StringContent(folder), "folder" },
            { new StringContent(allowDuplicate ? "true" : "false"), "allowDuplicate" },
        };
        var response = await client.PostAsync(new Uri("/api/files", UriKind.Relative), form, Ct);
        return (response.StatusCode, (await response.Content.ReadFromJsonAsync<UploadResultDto>(Json, Ct))!);
    }

    private static async Task<FileListDto> SearchAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<FileListDto>($"/api/files?{query}", Json, Ct))!;

    [Fact]
    public async Task UploadReadsMetadataAndKeepsTheThumbnail()
    {
        using var client = await NewUserAsync();

        var (status, result) = await UploadAsync(client, TestModels.ThreeMf(), "projekt.3mf", "Teile/Neu");

        status.Should().Be(HttpStatusCode.Created);
        result.File!.Path.Should().Be("Teile/Neu/projekt.3mf");
        var detail = await client.GetFromJsonAsync<FileDetailDto>($"/api/files/{result.File.Id}", Json, Ct);
        detail!.TriangleCount.Should().Be(8);
        detail.PrintSettings.Material.Should().Be("PETG");
        (await client.GetByteArrayAsync($"/api/files/{result.File.Id}/thumbnail", Ct)).Should().Equal(TestModels.Png);
        (await client.GetByteArrayAsync($"/api/files/{result.File.Id}/content", Ct)).Should().StartWith("PK"u8.ToArray());
        (await client.GetFromJsonAsync<string[]>("/api/library/folders", Ct)).Should().Equal("Teile", "Teile/Neu");
    }

    [Fact]
    public async Task DuplicatesAreReportedAndStoredOnlyOnRequest()
    {
        using var client = await NewUserAsync();
        // All users share one model folder, so the name must not be used by another test.
        await UploadAsync(client, TestModels.BinaryStl(), "doppelt.stl");

        var (refused, duplicate) = await UploadAsync(client, TestModels.BinaryStl(), "doppelt.stl");
        var (accepted, second) = await UploadAsync(client, TestModels.BinaryStl(), "doppelt.stl", allowDuplicate: true);

        refused.Should().Be(HttpStatusCode.Conflict);
        duplicate.Duplicates.Should().ContainSingle().Which.Path.Should().Be("doppelt.stl");
        accepted.Should().Be(HttpStatusCode.Created);
        second.File!.Path.Should().Be("doppelt (2).stl");
    }

    [Fact]
    public async Task SeveralFilesGetACategoryAndMoreTagsAtOnce()
    {
        using var client = await NewUserAsync();
        var (_, first) = await UploadAsync(client, TestModels.BinaryStl(), "a.stl");
        var (_, second) = await UploadAsync(client, TestModels.BinaryStl("zwei"), "b.stl");
        var created = await client.PostAsJsonAsync("/api/library/categories", new { name = "Haushalt" }, Ct);
        var category = (await created.Content.ReadFromJsonAsync<CategoryDto>(Ct))!;
        var ids = new[] { first.File!.Id, second.File!.Id };
        (await client.PutAsJsonAsync($"/api/files/{ids[0]}", new { name = "a", description = "", notes = "", tags = new[] { "Alt" }, links = Array.Empty<string>(), printSettings = new { } }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await client.PostAsJsonAsync("/api/files/assign", new { ids, setCategory = true, categoryId = category.Id, addTags = new[] { "Neu", "alt", "Wand" } }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<AssignedDto>(Ct))!.Files.Should().Be(2);
        var groups = (await client.GetFromJsonAsync<FileGroupsDto>("/api/library/groups", Json, Ct))!;
        groups.Categories.Single().Files.Should().Be(2);
        groups.Tags.Select(t => (t.Name, t.Files)).Should().Equal(("Alt", 2), ("Neu", 2), ("Wand", 2));

        // Only tags: the category stays. Removing the category works as well.
        (await client.PostAsJsonAsync("/api/files/assign", new { ids, setCategory = false, addTags = new[] { "Mehr" } }, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SearchAsync(client, $"categoryId={category.Id}")).Total.Should().Be(2);
        (await client.PostAsJsonAsync("/api/files/assign", new { ids, setCategory = true, categoryId = (Guid?)null }, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SearchAsync(client, "withoutCategory=true")).Total.Should().Be(2);

        (await client.PostAsJsonAsync("/api/files/assign", new { ids, setCategory = false }, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/files/assign", new { ids, setCategory = true, categoryId = Guid.NewGuid() }, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/files/assign", new { ids = new[] { Guid.NewGuid() }, setCategory = false, addTags = new[] { "x" } }, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task APrintBooksTheSpoolAndChangingOrDeletingItGivesTheGramsBack()
    {
        using var client = await NewUserAsync();
        var (_, uploaded) = await UploadAsync(client, TestModels.BinaryStl(), "teil.stl");
        var address = $"/api/files/{uploaded.File!.Id}";
        var spoolData = new { diameterMm = 1.75, weightGrams = 1000, priceAmount = 20.0, priceUnit = "Kilogram" };
        (await client.PostAsJsonAsync(
            "/api/filaments",
            new { filament = new { material = "PLA", colorName = "Rot", colorHex = "#FF0000" }, spools = new { spool = spoolData, count = 1 } },
            Ct)).StatusCode.Should().Be(HttpStatusCode.Created);
        var spool = (await client.GetFromJsonAsync<StockDto>("/api/filaments", Json, Ct))!.Filaments[0].Spools[0];

        var logged = await client.PostAsJsonAsync(
            $"{address}/prints",
            new { succeeded = true, note = "", copies = 2, wastePercent = 10, lines = new[] { new { slot = 1, material = "PLA", colorHex = "#FF0000", spoolId = spool.Id, perCopyGrams = 10 } } },
            Ct);
        logged.StatusCode.Should().Be(HttpStatusCode.OK);
        var entry = (await logged.Content.ReadFromJsonAsync<PrintEntryDto>(Json, Ct))!;
        entry.TotalGrams.Should().Be(22m);
        entry.TotalCost.Should().Be(0.44m);
        (await client.GetFromJsonAsync<StockDto>("/api/filaments", Json, Ct))!.Filaments[0].Spools[0].RemainingGrams.Should().Be(978m);

        var report = (await client.GetFromJsonAsync<UsageReport>("/api/prints/usage", Json, Ct))!;
        report.Total.Grams.Should().Be(22m);
        report.Months.Should().ContainSingle();

        var changed = await client.PutAsJsonAsync(
            $"/api/prints/{entry.Id}",
            new { succeeded = true, note = "", copies = 1, wastePercent = 0, lines = new[] { new { slot = 1, material = "PLA", colorHex = "#FF0000", spoolId = spool.Id, perCopyGrams = 10 } } },
            Ct);
        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetFromJsonAsync<StockDto>("/api/filaments", Json, Ct))!.Filaments[0].Spools[0].RemainingGrams.Should().Be(990m);

        (await client.DeleteAsync(new Uri($"/api/prints/{entry.Id}", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<StockDto>("/api/filaments", Json, Ct))!.Filaments[0].Spools[0].RemainingGrams.Should().Be(1000m);
        (await client.GetFromJsonAsync<PrintEntryDto[]>($"{address}/prints", Json, Ct))!.Should().BeEmpty();
    }

    [Fact]
    public async Task SeveralFilesCanBeDownloadedAsOneArchive()
    {
        using var client = await NewUserAsync();
        var (_, first) = await UploadAsync(client, TestModels.BinaryStl(), "teil.stl", "Eins");
        var (_, second) = await UploadAsync(client, TestModels.BinaryStl("zwei"), "teil.stl", "Zwei");

        var prepared = await client.PostAsJsonAsync("/api/files/archive", new { ids = new[] { first.File!.Id, second.File!.Id } }, Ct);
        prepared.StatusCode.Should().Be(HttpStatusCode.OK);
        var archive = (await prepared.Content.ReadFromJsonAsync<ArchiveDto>(Json, Ct))!;

        // The address works without the token of the user, because a plain download cannot send it.
        using var anonymous = api.Factory.CreateClient();
        var download = await anonymous.GetAsync(new Uri(archive.Path, UriKind.Relative), Ct);
        download.StatusCode.Should().Be(HttpStatusCode.OK);
        download.Content.Headers.ContentType!.MediaType.Should().Be("application/zip");
        using var zip = new System.IO.Compression.ZipArchive(await download.Content.ReadAsStreamAsync(Ct));
        zip.Entries.Select(e => e.FullName).Should().Equal("teil.stl", "teil (2).stl");

        (await anonymous.GetAsync(new Uri("/api/files/archive/falsch/x.zip", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/files/archive", new { ids = new[] { Guid.NewGuid() } }, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/files/archive", new { ids = Array.Empty<Guid>() }, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TheSlicerGetsAStlModelThroughAShortLivedAddress()
    {
        using var client = await NewUserAsync();
        // The name is unique, because the library renames a duplicate ("teil (4).stl").
        var name = $"slicer-{Guid.NewGuid():N}.stl";
        var (_, uploaded) = await UploadAsync(client, TestModels.BinaryStl(), name);

        var response = await client.PostAsync(new Uri($"/api/files/{uploaded.File!.Id}/slicer-link", UriKind.Relative), null, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var link = (await response.Content.ReadFromJsonAsync<SlicerLinkDto>(Json, Ct))!;
        link.Path.Should().EndWith($"/{name}");

        // The slicer cannot sign in; the address itself is the proof.
        using var anonymous = api.Factory.CreateClient();
        var download = await anonymous.GetAsync(new Uri(link.Path, UriKind.Relative), Ct);
        download.StatusCode.Should().Be(HttpStatusCode.OK);
        download.Content.Headers.ContentType!.MediaType.Should().Be("model/stl");
        (await download.Content.ReadAsByteArrayAsync(Ct)).Should().Equal(TestModels.BinaryStl());

        (await anonymous.GetAsync(new Uri("/api/files/slicer/falsch/teil.stl", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsync(new Uri($"/api/files/{Guid.NewGuid()}/slicer-link", UriKind.Relative), null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FilesAreGroupedByCategoryAndTagAndCanBeFilteredByNone()
    {
        using var client = await NewUserAsync();
        var (_, first) = await UploadAsync(client, TestModels.BinaryStl(), "a.stl");
        var (_, second) = await UploadAsync(client, TestModels.BinaryStl("zwei"), "b.stl");
        await UploadAsync(client, TestModels.ThreeMf(), "c.3mf");
        var created = await client.PostAsJsonAsync("/api/library/categories", new { name = "Haushalt" }, Ct);
        var category = (await created.Content.ReadFromJsonAsync<CategoryDto>(Ct))!;
        async Task EditAsync(Guid id, Guid? categoryId, params string[] tags) =>
            (await client.PutAsJsonAsync($"/api/files/{id}", new { name = "x", description = "", notes = "", categoryId, tags, links = Array.Empty<string>(), printSettings = new { } }, Ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        await EditAsync(first.File!.Id, category.Id, "Wand", "Halter");
        await EditAsync(second.File!.Id, null, "Wand");

        var groups = (await client.GetFromJsonAsync<FileGroupsDto>("/api/library/groups", Json, Ct))!;

        groups.Categories.Select(c => (c.Name, c.Files)).Should().Equal(("Haushalt", 1));
        groups.WithoutCategory.Should().Be(2);
        groups.Tags.Select(t => (t.Name, t.Files)).Should().Equal(("Halter", 1), ("Wand", 2));
        groups.WithoutTags.Should().Be(1);
        (await SearchAsync(client, "withoutCategory=true")).Total.Should().Be(2);
        (await SearchAsync(client, "withoutTags=true")).Total.Should().Be(1);
        (await SearchAsync(client, "tags=Wand")).Total.Should().Be(2);
        (await SearchAsync(client, "tags=Halter")).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task TagsCanBeRenamedMergedAndDeleted()
    {
        using var client = await NewUserAsync();
        var (_, first) = await UploadAsync(client, TestModels.BinaryStl(), "a.stl");
        var (_, second) = await UploadAsync(client, TestModels.ThreeMf(), "b.3mf");
        async Task TagAsync(Guid id, params string[] tags) =>
            (await client.PutAsJsonAsync($"/api/files/{id}", new { name = "x", description = "", notes = "", tags, links = Array.Empty<string>(), printSettings = new { } }, Ct))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        await TagAsync(first.File!.Id, "Alt", "Beide");
        await TagAsync(second.File!.Id, "Neu", "Beide");
        async Task<TagDto[]> UsageAsync() => (await client.GetFromJsonAsync<TagDto[]>("/api/library/tags/usage", Ct))!;

        (await client.PutAsJsonAsync("/api/library/tags", new { name = "Alt", newName = "Neu" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await UsageAsync()).Select(t => (t.Name, t.Files)).Should().Equal(("Beide", 2), ("Neu", 2));

        (await client.DeleteAsync("/api/library/tags?name=Neu", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await UsageAsync()).Select(t => (t.Name, t.Files)).Should().Equal(("Beide", 2));
        (await client.DeleteAsync("/api/library/tags?name=Gibtsnicht", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SearchCoversTextTagsAndFilters()
    {
        using var client = await NewUserAsync();
        var (_, stl) = await UploadAsync(client, TestModels.BinaryStl(), "halter.stl", "Werkstatt");
        await UploadAsync(client, TestModels.ThreeMf(), "vase.3mf");
        var created = await client.PostAsJsonAsync("/api/library/categories", new { name = "Haushalt" }, Ct);
        var category = (await created.Content.ReadFromJsonAsync<CategoryDto>(Ct))!;

        var update = new
        {
            name = "Wandhalter",
            description = "für den Akkuschrauber",
            notes = "mit Stützen",
            categoryId = category.Id,
            tags = new[] { "Werkzeug", "Wand" },
            links = new[] { new { title = "Quelle", url = "https://www.printables.com/model/1" } },
            printSettings = new { layerHeightMm = 0.2, infillPercent = 20 },
        };
        (await client.PutAsJsonAsync($"/api/files/{stl.File!.Id}", update, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        // The second update replaces the tags and reuses an existing one.
        (await client.PutAsJsonAsync($"/api/files/{stl.File.Id}", update with { tags = ["werkzeug"] }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        foreach (var query in new[]
        {
            "search=akkuschrauber", "search=STÜTZEN", "search=werkz", "tags=Werkzeug", $"categoryId={category.Id}",
            "format=Stl", "folder=Werkstatt", "status=Available&search=wandhalter",
        })
        {
            (await SearchAsync(client, query)).Items.Should().ContainSingle(query).Which.Name.Should().Be("Wandhalter");
        }

        (await SearchAsync(client)).Total.Should().Be(2);
        (await client.GetFromJsonAsync<string[]>("/api/library/tags", Ct)).Should().Equal("Werkzeug");
    }

    [Fact]
    public async Task ScriptLinksAreRejected()
    {
        using var client = await NewUserAsync();
        var (_, upload) = await UploadAsync(client, TestModels.BinaryStl(), "teil.stl");

        var response = await client.PutAsJsonAsync(
            $"/api/files/{upload.File!.Id}",
            new { name = "x", links = new[] { new { title = "x", url = "javascript:alert(1)" } } },
            Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FilesCanBeMovedAndDeleted()
    {
        using var client = await NewUserAsync();
        var (_, upload) = await UploadAsync(client, TestModels.AsciiStl(), "teil.stl");
        var id = upload.File!.Id;

        var moved = await client.PostAsJsonAsync($"/api/files/{id}/move", new { folder = "Archiv", fileName = "alt.stl" }, Ct);
        var escape = await client.PostAsJsonAsync($"/api/files/{id}/move", new { folder = "../..", fileName = "alt.stl" }, Ct);

        (await moved.Content.ReadFromJsonAsync<FileDetailDto>(Json, Ct))!.File.Path.Should().Be("Archiv/alt.stl");
        escape.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetByteArrayAsync($"/api/files/{id}/content", Ct)).Should().Equal(TestModels.AsciiStl());
        (await client.DeleteAsync(new Uri($"/api/files/{id}?deleteFile=true", UriKind.Relative), Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SearchAsync(client)).Total.Should().Be(0);
    }

    [Fact]
    public async Task RenamingUpdatesTheShownNameUnlessOneWasChosen()
    {
        using var client = await NewUserAsync();
        // All users share one model folder, so the name must not be used by another test.
        var (_, upload) = await UploadAsync(client, TestModels.BinaryStl(), "umbenennen.stl");
        var address = $"/api/files/{upload.File!.Id}";

        async Task<FileDto> RenameAsync(string fileName)
        {
            var response = await client.PostAsJsonAsync($"{address}/move", new { folder = "", fileName }, Ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<FileDetailDto>(Json, Ct))!.File;
        }

        var renamed = await RenameAsync("Halter v1.2");
        (await client.PutAsJsonAsync(address, new { name = "Mein Halter" }, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        var again = await RenameAsync("neu.STL");
        var otherFormat = await client.PostAsJsonAsync($"{address}/move", new { folder = "", fileName = "neu.3mf" }, Ct);

        renamed.Path.Should().Be("Halter v1.2.stl");
        renamed.Name.Should().Be("Halter v1.2");
        again.Path.Should().Be("neu.STL");
        again.Name.Should().Be("Mein Halter");
        otherFormat.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MarksAndPrintsCanBeSetAndFiltered()
    {
        using var client = await NewUserAsync();
        var (_, upload) = await UploadAsync(client, TestModels.BinaryStl("marken"), "marken-test.stl");
        var address = $"/api/files/{upload.File!.Id}";

        var marked = await client.PutAsJsonAsync($"{address}/marks", new { stage = "Proven", isFavorite = true, wantToPrint = true }, Ct);
        var unknown = await client.PutAsJsonAsync($"{address}/marks", new { stage = 99, isFavorite = false, wantToPrint = false }, Ct);

        marked.StatusCode.Should().Be(HttpStatusCode.OK);
        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(client, "favorite=true")).Items.Should().ContainSingle().Which.Stage.Should().Be(ModelStage.Proven);
        (await SearchAsync(client, "wantToPrint=true")).Total.Should().Be(1);
        (await SearchAsync(client, "stage=Idea")).Total.Should().Be(0);
        (await SearchAsync(client, "neverPrinted=true")).Total.Should().Be(1);

        var logged = await client.PostAsJsonAsync($"{address}/prints", new { succeeded = true, note = "PETG, 0.2 mm", date = "2026-01-15" }, Ct);
        var failed = await client.PostAsJsonAsync($"{address}/prints", new { succeeded = false, note = "", date = (string?)null }, Ct);
        var future = await client.PostAsJsonAsync($"{address}/prints", new { succeeded = true, note = "", date = "2099-01-01" }, Ct);

        logged.StatusCode.Should().Be(HttpStatusCode.OK);
        failed.StatusCode.Should().Be(HttpStatusCode.OK);
        future.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(client, "neverPrinted=true")).Total.Should().Be(0);
        var detail = (await client.GetFromJsonAsync<FileDetailDto>(address, Json, Ct))!.File;
        detail.PrintCount.Should().Be(1);
        detail.FailedCount.Should().Be(1);
        detail.LastPrintedAtUtc.Should().Be(new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc));
        var prints = (await client.GetFromJsonAsync<PrintEntryDto[]>($"{address}/prints", Json, Ct))!;
        prints.Should().HaveCount(2);
        prints.Should().Contain(p => p.Note == "PETG, 0.2 mm");

        (await client.DeleteAsync(new Uri($"/api/files/prints/{prints[0].Id}", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<PrintEntryDto[]>($"{address}/prints", Json, Ct))!.Should().ContainSingle();
    }

    [Fact]
    public async Task PhotosAreStoredPerFileAndOnlyForTheOwner()
    {
        using var client = await NewUserAsync();
        using var stranger = await NewUserAsync();
        var (_, upload) = await UploadAsync(client, TestModels.BinaryStl("foto"), "foto-test.stl");
        var address = $"/api/files/{upload.File!.Id}/photos";
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 0xFF, 0xD9];

        async Task<HttpResponseMessage> PostAsync(HttpClient who, byte[] bytes)
        {
            using var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return await who.PostAsync(new Uri(address, UriKind.Relative), content, Ct);
        }

        var added = await PostAsync(client, jpeg);
        var notAJpeg = await PostAsync(client, "GIF89a-not-a-jpeg"u8.ToArray());
        var foreign = await PostAsync(stranger, jpeg);

        added.StatusCode.Should().Be(HttpStatusCode.OK);
        notAJpeg.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var photo = (await added.Content.ReadFromJsonAsync<FilePhotoDto>(Json, Ct))!;
        (await client.GetFromJsonAsync<FilePhotoDto[]>(address, Json, Ct)).Should().ContainSingle().Which.Id.Should().Be(photo.Id);
        (await client.GetByteArrayAsync($"{address}/{photo.Id}", Ct)).Should().Equal(jpeg);
        (await stranger.GetAsync(new Uri($"{address}/{photo.Id}", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SearchAsync(client)).Items.Single().PhotoCount.Should().Be(1);

        (await client.DeleteAsync(new Uri($"{address}/{photo.Id}", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<FilePhotoDto[]>(address, Json, Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task ASharedModelCanBeReadWithoutAnAccountUntilTheLinkIsWithdrawn()
    {
        using var client = await NewUserAsync();
        using var stranger = await NewUserAsync();
        using var anonymous = api.Factory.CreateClient();
        var content = TestModels.BinaryStl("geteilt");
        var (_, upload) = await UploadAsync(client, content, "geteilt-test.stl");
        var address = $"/api/files/{upload.File!.Id}/shares";

        (await stranger.PostAsJsonAsync(new Uri(address, UriKind.Relative), new { expiresInDays = 7 }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        var created = await client.PostAsJsonAsync(new Uri(address, UriKind.Relative), new { expiresInDays = 7 }, Ct);
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var path = (await created.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Json, Ct)).GetProperty("path").GetString()!;
        var token = path["/geteilt/".Length..];

        var view = await anonymous.GetAsync(new Uri($"/api/public/{token}", UriKind.Relative), Ct);
        view.StatusCode.Should().Be(HttpStatusCode.OK);
        (await view.Content.ReadAsStringAsync(Ct)).Should().Contain("geteilt-test.stl").And.NotContain("notes");
        (await anonymous.GetByteArrayAsync(new Uri($"/api/public/{token}/content", UriKind.Relative), Ct)).Should().Equal(content);
        (await anonymous.GetAsync(new Uri("/api/public/falsch", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await anonymous.GetAsync(new Uri(address, UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var shares = (await client.GetFromJsonAsync<System.Text.Json.JsonElement>(address, Json, Ct)).EnumerateArray().ToList();
        shares.Should().ContainSingle();
        (await client.DeleteAsync(new Uri($"{address}/{shares[0].GetProperty("id").GetGuid()}", UriKind.Relative), Ct))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await anonymous.GetAsync(new Uri($"/api/public/{token}", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task VersionsAreGroupedLabelledAndLeftAgain()
    {
        using var client = await NewUserAsync();
        var (_, first) = await UploadAsync(client, TestModels.BinaryStl("v1"), "halter-v1-test.stl");
        var (_, second) = await UploadAsync(client, TestModels.BinaryStl("v2"), "halter-v2-test.stl");
        var ids = new[] { first.File!.Id, second.File!.Id };

        var grouped = await client.PostAsJsonAsync(new Uri("/api/files/versions", UriKind.Relative), new { ids }, Ct);
        grouped.StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PutAsJsonAsync(new Uri($"/api/files/{ids[1]}/version", UriKind.Relative), new { label = "v2" }, Ct))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var members = await client.GetFromJsonAsync<FileDto[]>($"/api/files/{ids[0]}/versions", Json, Ct);
        members.Should().HaveCount(2);
        members!.Select(m => m.VersionGroupId).Distinct().Should().ContainSingle().Which.Should().NotBeNull();

        (await client.DeleteAsync(new Uri($"/api/files/{ids[0]}/version", UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<FileDto[]>($"/api/files/{ids[1]}/versions", Json, Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task SourceAndLicenseAreSavedAndMustBeWebAddresses()
    {
        using var client = await NewUserAsync();
        var (_, upload) = await UploadAsync(client, TestModels.BinaryStl("quelle"), "quelle-test.stl");
        var address = new Uri($"/api/files/{upload.File!.Id}", UriKind.Relative);

        var bad = await client.PutAsJsonAsync(address, new { name = "q", sourceUrl = "javascript:alert(1)" }, Ct);
        var good = await client.PutAsJsonAsync(address, new { name = "q", author = "Eva", sourceUrl = "https://example.org/m/1", license = "CC BY 4.0" }, Ct);

        bad.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        good.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await client.GetFromJsonAsync<FileDetailDto>(address, Json, Ct);
        (detail!.Author, detail.SourceUrl, detail.License).Should().Be(("Eva", "https://example.org/m/1", "CC BY 4.0"));
    }

    [Fact]
    public async Task OtherUsersCannotSeeAFile()
    {
        using var owner = await NewUserAsync();
        using var stranger = await NewUserAsync();
        var (_, upload) = await UploadAsync(owner, TestModels.BinaryStl(), "geheim.stl");

        foreach (var path in new[] { "", "/content", "/thumbnail" })
        {
            var response = await stranger.GetAsync(new Uri($"/api/files/{upload.File!.Id}{path}", UriKind.Relative), Ct);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        (await SearchAsync(stranger)).Total.Should().Be(0);
    }

    [Fact]
    public async Task BrowserThumbnailsAreAcceptedAsPngOnly()
    {
        using var client = await NewUserAsync();
        var (_, upload) = await UploadAsync(client, TestModels.BinaryStl(), "teil.stl");
        var address = new Uri($"/api/files/{upload.File!.Id}/thumbnail", UriKind.Relative);

        async Task<HttpStatusCode> PutAsync(byte[] bytes)
        {
            using var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return (await client.PutAsync(address, content, Ct)).StatusCode;
        }

        (await PutAsync("<svg/>"u8.ToArray())).Should().Be(HttpStatusCode.BadRequest);
        (await PutAsync(TestModels.Png)).Should().Be(HttpStatusCode.OK);
        (await client.GetByteArrayAsync(address, Ct)).Should().Equal(TestModels.Png);
    }
}
