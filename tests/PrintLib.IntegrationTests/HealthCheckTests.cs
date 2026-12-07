using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MariaDb;

namespace PrintLib.IntegrationTests;

public sealed class HealthCheckTests : IAsyncLifetime
{
    private readonly MariaDbContainer _database = new MariaDbBuilder("mariadb:12.3").Build();
    private readonly string _data = Directory.CreateTempSubdirectory("printlib-").FullName;

    public async ValueTask InitializeAsync() => await _database.StartAsync();

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        Directory.Delete(_data, recursive: true);
    }

    [Fact]
    public async Task ReadinessReportsHealthyWithRealDatabase()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
            builder.UseSetting("Database:MigrateOnStartup", "true");
            builder.UseSetting("LIBRARY_PATH", Path.Combine(_data, "library"));
            builder.UseSetting("THUMBNAIL_PATH", Path.Combine(_data, "thumbnails"));
        });
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
