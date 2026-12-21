using System.Text.RegularExpressions;
using PrintLib.Application.Common;

namespace PrintLib.Application.Printing;

/// <summary>Where to reach the printer. Without host, serial and access code nothing is watched.</summary>
public sealed record PrinterConfig(string Host, string Serial, string AccessCode, string OwnerEmail)
{
    public bool IsConfigured => Host.Length > 0 && Serial.Length > 0 && AccessCode.Length > 0;
}

/// <param name="Source">"ui" (saved here), "env" (from the .env file) or "none".</param>
public sealed record PrinterSettingsView(string Host, string Serial, bool HasAccessCode, string OwnerEmail, string Source);

/// <param name="AccessCode">Empty or null keeps the saved code.</param>
public sealed record PrinterSettingsRequest(string Host, string Serial, string? AccessCode, string OwnerEmail);

public sealed record PrinterTestStep(bool Ok, string Message);

/// <param name="State">What the printer reports ("IDLE", "RUNNING" …), if it answered.</param>
public sealed record PrinterTestResult(PrinterTestStep Connection, PrinterTestStep Files, string State, int FileCount);

public interface IPrinterSettingsStore
{
    /// <summary>The saved settings with the access code readable, or null if nothing was saved.</summary>
    Task<PrinterConfig?> LoadAsync(CancellationToken cancellationToken);

    Task SaveAsync(PrinterConfig config, CancellationToken cancellationToken);
}

public interface IPrinterTester
{
    Task<PrinterTestResult> TestAsync(PrinterConfig config, CancellationToken cancellationToken);
}

/// <summary>What the watching of the printer follows.</summary>
public interface IPrinterRuntime
{
    /// <summary>The values of the .env file; used as long as nothing is saved.</summary>
    PrinterConfig Environment { get; }

    /// <summary>The settings changed: the watching connects anew.</summary>
    void NotifyChanged();
}

public sealed partial class PrinterSettingsService(IPrinterSettingsStore store, IPrinterTester tester, IPrinterRuntime runtime)
{
    public async Task<PrinterSettingsView> GetAsync(CancellationToken cancellationToken)
    {
        if (await store.LoadAsync(cancellationToken) is { } saved)
        {
            return new PrinterSettingsView(saved.Host, saved.Serial, saved.AccessCode.Length > 0, saved.OwnerEmail, "ui");
        }

        var env = runtime.Environment;
        return new PrinterSettingsView(
            env.Host, env.Serial, env.AccessCode.Length > 0, env.OwnerEmail, env.IsConfigured || env.Host.Length > 0 ? "env" : "none");
    }

    public async Task SaveAsync(PrinterSettingsRequest request, CancellationToken cancellationToken)
    {
        var config = await ResolveAsync(request, cancellationToken);
        await store.SaveAsync(config, cancellationToken);
        runtime.NotifyChanged();
    }

    /// <summary>Tries the values of the form without saving them.</summary>
    public async Task<PrinterTestResult> TestAsync(PrinterSettingsRequest request, CancellationToken cancellationToken)
    {
        var config = await ResolveAsync(request, cancellationToken);
        if (!config.IsConfigured)
        {
            throw new AppException(ErrorKind.Invalid, "printerIncomplete", "Bitte Adresse, Seriennummer und Zugangscode eintragen.");
        }

        return await tester.TestAsync(config, cancellationToken);
    }

    private async Task<PrinterConfig> ResolveAsync(PrinterSettingsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var host = request.Host.Trim();
        var serial = request.Serial.Trim();
        var email = request.OwnerEmail.Trim();
        var code = request.AccessCode?.Trim() ?? string.Empty;
        if (host.Length > 0 && !Host().IsMatch(host))
        {
            throw new AppException(ErrorKind.Invalid, "printerHost", "Die Adresse ist ungültig. Erlaubt sind IP-Adresse oder Rechnername ohne http://.");
        }

        if (serial.Length > 0 && !Serial().IsMatch(serial))
        {
            throw new AppException(ErrorKind.Invalid, "printerSerial", "Die Seriennummer ist ungültig (Buchstaben und Ziffern).");
        }

        if (code.Length > 0 && !Code().IsMatch(code))
        {
            throw new AppException(ErrorKind.Invalid, "printerCode", "Der Zugangscode ist ungültig (Buchstaben und Ziffern).");
        }

        if (email.Length > 0 && (email.Length > 254 || !email.Contains('@', StringComparison.Ordinal)))
        {
            throw new AppException(ErrorKind.Invalid, "printerOwner", "Die E-Mail-Adresse des Kontos ist ungültig.");
        }

        if (code.Length == 0)
        {
            // The code is never sent to the browser; an empty field keeps the one that is in use.
            code = (await store.LoadAsync(cancellationToken))?.AccessCode ?? runtime.Environment.AccessCode;
        }

        return new PrinterConfig(host, serial, code, email);
    }

    [GeneratedRegex(@"^[A-Za-z0-9]([A-Za-z0-9.\-]{0,253}[A-Za-z0-9])?$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Host();

    [GeneratedRegex(@"^[A-Za-z0-9]{6,40}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Serial();

    [GeneratedRegex(@"^[A-Za-z0-9]{4,40}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Code();
}
