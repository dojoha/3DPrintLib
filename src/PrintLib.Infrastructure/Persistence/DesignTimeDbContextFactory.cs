using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PrintLib.Infrastructure.Persistence;

/// <summary>Used by "dotnet ef" only; no database connection is opened for creating migrations.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql("Server=localhost;Database=printlib", DependencyInjection.ServerVersion)
            .Options);
}
