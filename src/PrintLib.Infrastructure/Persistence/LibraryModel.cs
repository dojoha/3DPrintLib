using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrintLib.Domain.Library;
using PrintLib.Infrastructure.Identity;

namespace PrintLib.Infrastructure.Persistence;

internal static class LibraryModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<Category>(category =>
        {
            category.Property(c => c.Name).HasMaxLength(100);
            category.HasIndex(c => new { c.OwnerId, c.Name }).IsUnique();
            category.HasOne<AppUser>().WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Tag>(tag =>
        {
            tag.Property(t => t.Name).HasMaxLength(50);
            tag.HasIndex(t => new { t.OwnerId, t.Name });
            tag.HasOne<AppUser>().WithMany().HasForeignKey(t => t.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LibraryFile>(file =>
        {
            file.ToTable("Files");

            file.Property(f => f.RootKey).HasMaxLength(64);

            // Binary collation: paths are case sensitive on Linux.
            file.Property(f => f.RelativePath).HasMaxLength(600).UseCollation("utf8mb4_bin");
            file.Property(f => f.Sha256).HasMaxLength(64);
            file.Property(f => f.Name).HasMaxLength(200);
            file.Property(f => f.Format).HasConversion<string>().HasMaxLength(16);
            file.Property(f => f.Status).HasConversion<string>().HasMaxLength(16);
            file.Property(f => f.Stage).HasConversion<string>().HasMaxLength(16).HasDefaultValue(ModelStage.None);
            file.Property(f => f.Material).HasMaxLength(LibraryFile.MaterialLength);
            file.Property(f => f.Author).HasMaxLength(200);
            file.Property(f => f.SourceUrl).HasMaxLength(2000);
            file.Property(f => f.License).HasMaxLength(100);
            file.Property(f => f.VersionLabel).HasMaxLength(50);
            file.HasIndex(f => new { f.OwnerId, f.VersionGroupId });
            file.Property(f => f.ThumbnailVersion).HasMaxLength(32);
            AsJson(file.Property(f => f.Links));
            AsJson(file.Property(f => f.PrintSettings));
            AsJson(file.Property(f => f.Metadata));
            AsJson(file.Property(f => f.Dimensions));

            file.HasIndex(f => new { f.OwnerId, f.RootKey, f.RelativePath }).IsUnique();
            file.HasIndex(f => new { f.OwnerId, f.Sha256 });
            file.HasIndex(f => new { f.OwnerId, f.Name });
            file.HasOne<AppUser>().WithMany().HasForeignKey(f => f.OwnerId).OnDelete(DeleteBehavior.Cascade);
            file.HasOne(f => f.Category).WithMany().HasForeignKey(f => f.CategoryId).OnDelete(DeleteBehavior.SetNull);
            file.HasMany(f => f.Tags).WithMany().UsingEntity(join => join.ToTable("FileTags"));
        });

        builder.Entity<FilePhoto>(photo =>
        {
            photo.Property(p => p.Id).ValueGeneratedNever();
            photo.Property(p => p.Jpeg).HasColumnType("mediumblob");
            photo.HasIndex(p => new { p.FileId, p.CreatedAtUtc });
            photo.HasOne<LibraryFile>().WithMany().HasForeignKey(p => p.FileId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ModelShare>(share =>
        {
            share.Property(s => s.Id).ValueGeneratedNever();
            share.Property(s => s.TokenHash).HasMaxLength(64);
            share.HasIndex(s => s.TokenHash).IsUnique();
            share.HasOne<LibraryFile>().WithMany().HasForeignKey(s => s.FileId).OnDelete(DeleteBehavior.Cascade);
        });

        // Ids are set by the application, so that new rows are inserted and not updated.
        builder.Entity<LibraryFile>().Property(f => f.Id).ValueGeneratedNever();
        builder.Entity<Tag>().Property(t => t.Id).ValueGeneratedNever();
        builder.Entity<Category>().Property(c => c.Id).ValueGeneratedNever();
    }

    internal static void AsJson<T>(PropertyBuilder<T> property) => property
        .HasConversion(
            value => Serialize(value),
            json => Deserialize<T>(json),
            new ValueComparer<T>(
                (left, right) => Serialize(left) == Serialize(right),
                value => Serialize(value).GetHashCode(StringComparison.Ordinal),
                value => Deserialize<T>(Serialize(value))))
        .HasColumnType("longtext");

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    private static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web)!;
}
