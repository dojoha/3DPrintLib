using Microsoft.EntityFrameworkCore;
using PrintLib.Domain.Import;
using PrintLib.Infrastructure.Identity;

namespace PrintLib.Infrastructure.Persistence;

internal static class ImportModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<ImportGrant>(grant =>
        {
            grant.HasKey(g => new { g.UserId, g.RootKey });
            grant.Property(g => g.RootKey).HasMaxLength(64);
            grant.HasOne<AppUser>().WithMany().HasForeignKey(g => g.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ImportSource>(source =>
        {
            source.Property(s => s.Id).ValueGeneratedNever();
            source.Property(s => s.RootKey).HasMaxLength(64);
            source.Property(s => s.Folder).HasMaxLength(500).UseCollation("utf8mb4_bin");
            LibraryModel.AsJson(source.Property(s => s.Settings));
            source.HasIndex(s => new { s.OwnerId, s.RootKey, s.Folder }).IsUnique();
            source.HasOne<AppUser>().WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
