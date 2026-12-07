using Microsoft.EntityFrameworkCore;

namespace PrintLib.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
