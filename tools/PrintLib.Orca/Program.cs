using System.Globalization;
using PrintLib.Orca;

var logFile = Environment.GetEnvironmentVariable("PRINTLIB_LOG") is { Length: > 0 } configured
    ? configured
    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PrintLib", "printlib-orca.log");

void Log(string message)
{
    Console.WriteLine(message);
    try
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(logFile))!);
        File.AppendAllText(logFile, $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {message}{Environment.NewLine}");
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
        // Without a log the work still goes on.
    }
}

var command = args.FirstOrDefault();
Settings settings;
try
{
    settings = Settings.Load(AppContext.BaseDirectory);
}
catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
{
    Log($"Fehler in {Settings.FileName}: {exception.Message}");
    return command == "post" ? 0 : 1;
}

switch (command)
{
    case "post":
        return await Commands.PostAsync(args[1..], settings, Log);
    case "open" when args.Length > 1:
        return await Commands.OpenAsync(args[1], settings, Log);
    case "register":
        return Commands.Register(Log);
    default:
        Console.WriteLine("printlib-orca post [--dry-run] <datei.gcode|datei.gcode.3mf> | open <adresse> | register");
        return 1;
}
