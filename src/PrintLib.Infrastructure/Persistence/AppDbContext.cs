using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Import;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;
using PrintLib.Domain.Projects;
using PrintLib.Domain.Users;
using PrintLib.Infrastructure.Identity;

namespace PrintLib.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<LibraryFile> Files => Set<LibraryFile>();

    public DbSet<FilePhoto> FilePhotos => Set<FilePhoto>();

    public DbSet<ModelShare> ModelShares => Set<ModelShare>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<ImportGrant> ImportGrants => Set<ImportGrant>();

    public DbSet<ImportSource> ImportSources => Set<ImportSource>();

    public DbSet<Filament> Filaments => Set<Filament>();

    public DbSet<Spool> Spools => Set<Spool>();

    public DbSet<SpoolBooking> SpoolBookings => Set<SpoolBooking>();

    public DbSet<SpoolPhoto> SpoolPhotos => Set<SpoolPhoto>();

    public DbSet<FilamentSettings> FilamentSettings => Set<FilamentSettings>();

    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();

    public DbSet<PrintJobSlot> PrintJobSlots => Set<PrintJobSlot>();

    public DbSet<SlicerToken> SlicerTokens => Set<SlicerToken>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectFolder> ProjectFolders => Set<ProjectFolder>();

    public DbSet<ProjectFile> ProjectFiles => Set<ProjectFile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        LibraryModel.Configure(builder);
        ImportModel.Configure(builder);
        FilamentModel.Configure(builder);
        PrintingModel.Configure(builder);
        ProjectModel.Configure(builder);

        builder.Entity<RefreshToken>(token =>
        {
            token.Property(t => t.TokenHash).HasMaxLength(64);
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => t.FamilyId);
            token.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
