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
            job.Property(j => j.Code).HasMaxLength(32);
            job.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
            job.Property(j => j.Warning).HasMaxLength(2000);
            job.Property(j => j.Note).HasMaxLength(500);
            job.Property(j => j.Version).IsConcurrencyToken();
            job.Ignore(j => j.IsBooked);
            job.Ignore(j => j.HasPlan);
            job.HasIndex(j => j.Code);
            job.HasIndex(j => j.Status);
            job.HasIndex(j => new { j.OwnerId, j.CreatedAtUtc });
            job.HasOne<AppUser>().WithMany().HasForeignKey(j => j.OwnerId).OnDelete(DeleteBehavior.Cascade);
            job.HasOne<LibraryFile>().WithMany().HasForeignKey(j => j.FileId).OnDelete(DeleteBehavior.SetNull);
            job.HasMany(j => j.Slots).WithOne().HasForeignKey(s => s.JobId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PrintJobSlot>(slot =>
        {
            slot.Property(s => s.Id).ValueGeneratedNever();
            slot.Property(s => s.Material).HasMaxLength(50);
            slot.Property(s => s.ColorHex).HasMaxLength(9);
            slot.Property(s => s.PlannedGrams).HasPrecision(9, 2);
            slot.Property(s => s.PlannedMillimetres).HasPrecision(12, 2);
            slot.Property(s => s.BookedGrams).HasPrecision(9, 1);
            slot.HasOne<Spool>().WithMany().HasForeignKey(s => s.SpoolId).OnDelete(DeleteBehavior.SetNull);
        });

        // The movements of a job stay when the job is deleted, only the reference goes.
        builder.Entity<SpoolBooking>()
            .HasOne<PrintJob>().WithMany().HasForeignKey(b => b.JobId).OnDelete(DeleteBehavior.SetNull);

        builder.Entity<SlicerToken>(token =>
        {
            token.HasKey(t => t.UserId);
            token.Property(t => t.UserId).ValueGeneratedNever();
            token.Property(t => t.TokenHash).HasMaxLength(64);
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasOne<AppUser>().WithOne().HasForeignKey<SlicerToken>(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
