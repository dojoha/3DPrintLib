using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PrintLib.Application.Printing;
using PrintLib.Domain.Printing;

namespace PrintLib.Infrastructure.Persistence;

internal sealed class PrinterSettingsStore(AppDbContext db, IDataProtectionProvider protection, TimeProvider time) : IPrinterSettingsStore
{
    private IDataProtector Protector => protection.CreateProtector("printer-access-code");

    public async Task<PrinterConfig?> LoadAsync(CancellationToken cancellationToken)
    {
        var row = await db.PrinterSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        string code;
        try
        {
            code = row.ProtectedAccessCode.Length == 0 ? string.Empty : Protector.Unprotect(row.ProtectedAccessCode);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            // The keys are gone (new volume): the code has to be entered again.
            code = string.Empty;
        }

        return new PrinterConfig(row.Host, row.Serial, code, row.OwnerEmail);
    }

    public async Task SaveAsync(PrinterConfig config, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(config);
        var row = await db.PrinterSettings.SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            row = new PrinterSettings();
            db.PrinterSettings.Add(row);
        }

        row.Host = config.Host;
        row.Serial = config.Serial;
        row.OwnerEmail = config.OwnerEmail;
        row.ProtectedAccessCode = config.AccessCode.Length == 0 ? string.Empty : Protector.Protect(config.AccessCode);
        row.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
    }
}
