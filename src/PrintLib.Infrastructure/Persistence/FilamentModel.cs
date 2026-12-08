using Microsoft.EntityFrameworkCore;
using PrintLib.Domain.Filaments;
using PrintLib.Infrastructure.Identity;

namespace PrintLib.Infrastructure.Persistence;

internal static class FilamentModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<Filament>(filament =>
        {
            filament.Property(f => f.Id).ValueGeneratedNever();
            filament.Property(f => f.Material).HasMaxLength(50);
            filament.Property(f => f.ColorName).HasMaxLength(50);
            filament.Property(f => f.ColorHex).HasMaxLength(7);
            filament.Ignore(f => f.RemainingGrams);
            filament.HasIndex(f => new { f.OwnerId, f.Material, f.ColorName }).IsUnique();
            filament.HasOne<AppUser>().WithMany().HasForeignKey(f => f.OwnerId).OnDelete(DeleteBehavior.Cascade);
            filament.HasMany(f => f.Spools).WithOne().HasForeignKey(s => s.FilamentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Spool>(spool =>
        {
            spool.Property(s => s.Id).ValueGeneratedNever();
            spool.Property(s => s.Manufacturer).HasMaxLength(100);
            spool.Property(s => s.ProductType).HasMaxLength(100);
            spool.Property(s => s.DiameterMm).HasPrecision(4, 2);
            spool.Property(s => s.WeightGrams).HasPrecision(9, 1);
            spool.Property(s => s.RemainingGrams).HasPrecision(9, 1);
            spool.Property(s => s.PriceAmount).HasPrecision(10, 4);
            spool.Property(s => s.PriceUnit).HasConversion<string>().HasMaxLength(16);
            spool.Property(s => s.Location).HasMaxLength(100);
            spool.Property(s => s.PhotoVersion).HasMaxLength(32);
            spool.Ignore(s => s.PricePerKilogram);
        });

        builder.Entity<SpoolBooking>(booking =>
        {
            booking.Property(b => b.Id).ValueGeneratedNever();
            booking.Property(b => b.ChangeGrams).HasPrecision(9, 1);
            booking.Property(b => b.RemainingGrams).HasPrecision(9, 1);
            booking.Property(b => b.Reason).HasMaxLength(200);
            booking.HasOne<Spool>().WithMany().HasForeignKey(b => b.SpoolId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SpoolPhoto>(photo =>
        {
            photo.HasKey(p => p.SpoolId);
            photo.Property(p => p.SpoolId).ValueGeneratedNever();
            photo.Property(p => p.Jpeg).HasColumnType("mediumblob");
            photo.HasOne<Spool>().WithOne().HasForeignKey<SpoolPhoto>(p => p.SpoolId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FilamentSettings>(settings =>
        {
            settings.HasKey(s => s.UserId);
            settings.Property(s => s.UserId).ValueGeneratedNever();
            settings.HasOne<AppUser>().WithOne().HasForeignKey<FilamentSettings>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
