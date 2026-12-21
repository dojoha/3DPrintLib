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
            job.Property(j => j.Source).HasConversion<string>().HasMaxLength(16);
            job.Property(j => j.WastePercent).HasPrecision(5, 2);
            job.Property(j => j.ExternalKey).HasMaxLength(250);
            job.HasIndex(j => new { j.OwnerId, j.ExternalKey }).IsUnique();
            job.HasMany(j => j.Usage).WithOne().HasForeignKey(u => u.JobId).OnDelete(DeleteBehavior.Cascade);
            job.HasIndex(j => j.Status);
            job.HasIndex(j => new { j.OwnerId, j.CreatedAtUtc });
            job.HasOne<AppUser>().WithMany().HasForeignKey(j => j.OwnerId).OnDelete(DeleteBehavior.Cascade);
            job.HasOne<LibraryFile>().WithMany().HasForeignKey(j => j.FileId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<PrintUsage>(line =>
        {
            line.ToTable("PrintJobUsages");
            line.Property(u => u.Id).ValueGeneratedNever();
            line.Property(u => u.Material).HasMaxLength(40);
            line.Property(u => u.ColorHex).HasMaxLength(9);
            line.Property(u => u.PerCopyMillimetres).HasPrecision(12, 2);
            line.Property(u => u.PerCopyGrams).HasPrecision(10, 2);
            line.Property(u => u.ExtraGrams).HasPrecision(10, 2);
            line.Property(u => u.PerCopyCost).HasPrecision(10, 2);
            line.Property(u => u.BookedGrams).HasPrecision(10, 2);
            line.Property(u => u.Cost).HasPrecision(10, 2);
            line.HasIndex(u => u.SpoolId);
            line.HasOne<Spool>().WithMany().HasForeignKey(u => u.SpoolId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<PrinterSettings>(settings =>
        {
            settings.Property(p => p.Id).ValueGeneratedNever();
            settings.Property(p => p.Host).HasMaxLength(255);
            settings.Property(p => p.Serial).HasMaxLength(40);
            settings.Property(p => p.ProtectedAccessCode).HasMaxLength(500);
            settings.Property(p => p.OwnerEmail).HasMaxLength(254);
        });

        // The movements of a spool stay when an entry is deleted, only the reference goes.
        builder.Entity<SpoolBooking>()
            .HasOne<PrintJob>().WithMany().HasForeignKey(b => b.JobId).OnDelete(DeleteBehavior.SetNull);
    }
}
