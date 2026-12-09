using Microsoft.EntityFrameworkCore;
using PrintLib.Domain.Library;
using PrintLib.Domain.Projects;
using PrintLib.Infrastructure.Identity;

namespace PrintLib.Infrastructure.Persistence;

internal static class ProjectModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<Project>(project =>
        {
            project.Property(p => p.Id).ValueGeneratedNever();
            project.Property(p => p.Name).HasMaxLength(200);
            LibraryModel.AsJson(project.Property(p => p.Links));
            project.HasIndex(p => new { p.OwnerId, p.Name }).IsUnique();
            project.HasOne<AppUser>().WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Cascade);
            project.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.SetNull);
            project.HasMany(p => p.Tags).WithMany().UsingEntity(join => join.ToTable("ProjectTags"));
        });

        builder.Entity<ProjectFolder>(folder =>
        {
            folder.Property(f => f.Id).ValueGeneratedNever();
            folder.Property(f => f.Path).HasMaxLength(500);
            folder.HasIndex(f => new { f.ProjectId, f.Path }).IsUnique();
            folder.HasOne<Project>().WithMany().HasForeignKey(f => f.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProjectFile>(file =>
        {
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.Folder).HasMaxLength(500);
            file.Property(f => f.Name).HasMaxLength(200);
            file.Property(f => f.Sha256).HasMaxLength(64);
            file.Property(f => f.StoredPath).HasMaxLength(300);
            file.HasIndex(f => new { f.ProjectId, f.DeletedAtUtc });
            file.HasOne<Project>().WithMany().HasForeignKey(f => f.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        // No foreign keys: the library entry and the project file are created and removed together by the service.
        builder.Entity<LibraryFile>().HasIndex(f => f.ProjectFileId);
        builder.Entity<LibraryFile>().HasIndex(f => f.ProjectId);
    }
}
