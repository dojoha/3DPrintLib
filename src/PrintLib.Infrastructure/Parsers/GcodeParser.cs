using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Parsers;

/// <summary>
/// G-code is stored as it is: no preview, no dimensions. Only a plausibility check, so that a binary
/// file with the wrong extension is not accepted.
/// </summary>
public sealed class GcodeParser : IModelFileParser
{
    private const int SampleLength = 4096;

    public ModelFormat Format => ModelFormat.Gcode;

    public string Extension => ".gcode";

    public async Task<ModelInfo> ParseAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var sample = new byte[SampleLength];
        var read = await content.ReadAtLeastAsync(sample, SampleLength, false, cancellationToken);
        if (read == 0)
        {
            throw new InvalidModelException("gcodeInvalid", "Die G-Code-Datei ist leer oder kein Text.");
        }

        // G-code is text; a zero byte means a binary file.
        for (var i = 0; i < read; i++)
        {
            if (sample[i] == 0)
            {
                throw new InvalidModelException("gcodeInvalid", "Die G-Code-Datei ist leer oder kein Text.");
            }
        }

        return new ModelInfo(0, null, [], new PrintSettings(), null);
    }
}
