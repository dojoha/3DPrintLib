using FluentFTP;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrintLib.Application.Gcode;

namespace PrintLib.Infrastructure.Printer;

/// <summary>
/// Fetches the sent file (.gcode.3mf) from the memory of the printer (FTPS, port 990, user "bblp") and reads its
/// consumption. The files lie in the root directory of the card; the folders "cache" and "model" are searched too.
/// </summary>
public sealed partial class PrinterFiles(IOptions<BambuOptions> options, ILogger<PrinterFiles> logger)
{
    private const long MaximumBytes = 300L * 1024 * 1024;
    private static readonly string[] Folders = ["/", "/cache", "/model"];

    /// <returns>The consumption, or null if the file was not found or could not be read.</returns>
    public async Task<GcodeUsageReport?> ReadUsageAsync(string jobName, string fileName, CancellationToken cancellationToken)
    {
        var printer = options.Value;
        try
        {
            using var client = new AsyncFtpClient(printer.Host, "bblp", printer.AccessCode, 990);
            client.Config.EncryptionMode = FtpEncryptionMode.Implicit;
            client.Config.ValidateAnyCertificate = true;
            client.Config.ConnectTimeout = 10_000;
            client.Config.ReadTimeout = 30_000;
            client.Config.DataConnectionEncryption = true;
            await client.Connect(cancellationToken);

            var path = await FindAsync(client, jobName, fileName, cancellationToken);
            if (path is null)
            {
                LogNotFound(jobName, fileName);
                return null;
            }

            await using var buffer = new MemoryStream();
            await client.DownloadStream(buffer, path, token: cancellationToken);
            if (buffer.Length > MaximumBytes)
            {
                return null;
            }

            buffer.Position = 0;
            return GcodeUsageReader.Read(buffer, path);
        }
#pragma warning disable CA1031 // The printer may be busy or the file gone; the print is entered without consumption then.
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(exception, jobName);
            return null;
        }
#pragma warning restore CA1031
    }

    private static async Task<string?> FindAsync(AsyncFtpClient client, string jobName, string fileName, CancellationToken cancellationToken)
    {
        var wanted = new List<string>();
        if (fileName.Length > 0)
        {
            wanted.Add(Path.GetFileName(fileName));
        }

        if (jobName.Length > 0)
        {
            wanted.AddRange([$"{jobName}.gcode.3mf", $"{jobName}.3mf", $"{jobName}.gcode"]);
        }

        foreach (var folder in Folders)
        {
            if (!await client.DirectoryExists(folder, cancellationToken))
            {
                continue;
            }

            var listing = await client.GetListing(folder, cancellationToken);
            var found = listing
                .Where(item => item.Type == FtpObjectType.File)
                .OrderByDescending(item => item.Modified)
                .FirstOrDefault(item => wanted.Contains(item.Name, StringComparer.OrdinalIgnoreCase));
            if (found is not null)
            {
                return found.FullName;
            }
        }

        return null;
    }

    [LoggerMessage(LogLevel.Warning, "The file of the print {Job} ({File}) was not found on the printer.")]
    private partial void LogNotFound(string job, string file);

    [LoggerMessage(LogLevel.Warning, "Could not read the file of the print {Job} from the printer.")]
    private partial void LogFailed(Exception exception, string job);
}
