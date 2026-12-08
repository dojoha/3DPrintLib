using System.IO.Compression;
using PrintLib.Orca;

namespace PrintLib.UnitTests;

public sealed class GcodeParserTests
{
    [Fact]
    public void ReadsSeveralFilamentsAndKeepsTheirSlotNumbers()
    {
        var result = GcodeParser.Parse(
        [
            "G1 X1",
            "; filament used [mm] = 4025.30, 0.00, 812.55",
            "; filament used [g] = 12.01, 0.00, 2.42",
            "; total filament used [g] = 14.43",
            "; estimated printing time (normal mode) = 1d 1h 2m 3s",
        ]);

        result.Filaments.Should().Equal(new FilamentUse(1, 12.01m, 4025.30m), new FilamentUse(3, 2.42m, 812.55m));
        result.PrintTimeSeconds.Should().Be(90_123);
    }

    [Fact]
    public void ReadsTheHeaderForBambuPrintersWithItsSlotNumbers()
    {
        var result = GcodeParser.Parse(
        [
            "; model printing time: 17m 33s; total estimated time: 24m 11s",
            "; total filament length [mm] : 1000.5,200",
            "; total filament weight [g] : 3.01,0.6",
            "; filament: 2,4",
        ]);

        result.Filaments.Should().Equal(new FilamentUse(2, 3.01m, 1000.5m), new FilamentUse(4, 0.6m, 200m));
        result.PrintTimeSeconds.Should().Be(1451);
    }

    [Fact]
    public void ToleratesMissingLinesAndNonsense()
    {
        GcodeParser.Parse(["G28", "; nothing here"]).Should().BeEquivalentTo(new GcodeSummary([], null));
        GcodeParser.Parse(["; filament used [mm] = 10, abc, 5"]).Filaments
            .Should().Equal(new FilamentUse(1, null, 10m), new FilamentUse(3, null, 5m));
        GcodeParser.Parse(["; filament used [g] = ", "; estimated printing time (normal mode) = soon"])
            .Should().BeEquivalentTo(new GcodeSummary([], null));
    }

    [Fact]
    public void AddsUpThePlatesOfASlicedProject()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.gcode.3mf");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                foreach (var plate in (int[])[1, 2])
                {
                    using var writer = new StreamWriter(zip.CreateEntry($"Metadata/plate_{plate}.gcode").Open());
                    writer.WriteLine("; filament used [g] = 1.5");
                    writer.WriteLine("; estimated printing time (normal mode) = 1m");
                }
            }

            var result = GcodeParser.ParseFile(path);

            result.Filaments.Should().ContainSingle().Which.Grams.Should().Be(3m);
            result.PrintTimeSeconds.Should().Be(120);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
