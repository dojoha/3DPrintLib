using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MariaDb;

namespace PrintLib.IntegrationTests;

/// <summary>The application against a real MariaDB. Shared by all tests of a class.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@example.org";
    public const string AdminPassword = "admin-password-123";

    private readonly MariaDbContainer _database = new MariaDbBuilder("mariadb:12.3").Build();
    private readonly string _data = Directory.CreateTempSubdirectory("printlib-").FullName;

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
            builder.UseSetting("Database:MigrateOnStartup", "true");
            builder.UseSetting("RateLimit:AuthPerMinute", "1000");
            builder.UseSetting("LIBRARY_PATH", Path.Combine(_data, "library"));
            builder.UseSetting("THUMBNAIL_PATH", Path.Combine(_data, "thumbnails"));
            builder.UseSetting("JWT_SIGNING_KEY", new string('k', 48));
            builder.UseSetting("ADMIN_EMAIL", AdminEmail);
            builder.UseSetting("ADMIN_PASSWORD", AdminPassword);
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _database.DisposeAsync();
        Directory.Delete(_data, recursive: true);
    }
}
