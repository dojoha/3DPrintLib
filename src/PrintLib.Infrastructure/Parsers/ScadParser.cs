using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Parsers;

/// <summary>
/// OpenSCAD source files are stored as they are: they are text, and there is no model to show or measure
/// before OpenSCAD has rendered them.
/// </summary>
public sealed class ScadParser : IModelFileParser
{
    private const int CheckedBytes = 64 * 1024;

    public ModelFormat Format => ModelFormat.Scad;

    public string Extension => ".scad";

    public async Task<ModelInfo> ParseAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var head = new byte[(int)Math.Min(content.Length, CheckedBytes)];
        var read = await content.ReadAtLeastAsync(head, head.Length, false, cancellationToken);
        if (read == 0 || Array.IndexOf(head, (byte)0, 0, read) >= 0)
        {
            // OpenSCAD code is text; a zero byte means a binary file.
            throw new InvalidModelException("scadInvalid", "Die OpenSCAD-Datei ist leer oder kein Text.");
        }

        return new ModelInfo(0, null, [], new PrintSettings(), null);
    }
}
