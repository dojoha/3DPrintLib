using Microsoft.EntityFrameworkCore;
using PrintLib.Domain.Filaments;
using PrintLib.Domain.Library;
using PrintLib.Domain.Printing;
using PrintLib.Infrastructure.Identity;

namespace PrintLib.Infrastructure.Persistence;

internal static class PrintingModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<PrintJob>(job =>
        {
            job.Property(j => j.Id).ValueGeneratedNever();
            job.Property(j => j.ProjectName).HasMaxLength(200);
            job.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
            job.Property(j => j.Note).HasMaxLength(500);
            job.HasIndex(j => j.Status);
            job.HasIndex(j => new { j.OwnerId, j.CreatedAtUtc });
            job.HasOne<AppUser>().WithMany().HasForeignKey(j => j.OwnerId).OnDelete(DeleteBehavior.Cascade);
            job.HasOne<LibraryFile>().WithMany().HasForeignKey(j => j.FileId).OnDelete(DeleteBehavior.SetNull);
        });

        // The movements of a spool stay when an entry is deleted, only the reference goes.
        builder.Entity<SpoolBooking>()
            .HasOne<PrintJob>().WithMany().HasForeignKey(b => b.JobId).OnDelete(DeleteBehavior.SetNull);
    }
}
