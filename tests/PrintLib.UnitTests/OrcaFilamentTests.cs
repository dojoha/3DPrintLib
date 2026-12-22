using System.IO.Compression;
using System.Text.Json.Nodes;
using PrintLib.Application.Filaments;
using PrintLib.Domain.Filaments;

namespace PrintLib.UnitTests;

public sealed class OrcaFilamentTests
{
    private static Filament Petg(string maker = "Prusament")
    {
        var filament = new Filament { OwnerId = Guid.NewGuid(), Material = "PETG", ColorName = "Blau", ColorHex = "#1f4eaa" };
        filament.Spools.Add(new Spool
        {
            FilamentId = filament.Id,
            Manufacturer = maker,
            DiameterMm = 1.75m,
            NozzleTemperature = 250,
            BedTemperature = 80,
            WeightGrams = 1000,
            PriceAmount = 25m,
            PriceUnit = PriceUnit.Spool,
            CreatedAtUtc = DateTime.UtcNow,
        });
        return filament;
    }

    [Fact]
    public void A_preset_exported_by_OrcaSlicer_is_read()
    {
        const string json = """{"name":"PETG","filament_type":["PETG"],"filament_vendor":["Generic"],"default_filament_colour":[""],"filament_cost":["30"]}""";

        OrcaFilaments.Parse(json).Should().Be(new OrcaPreset("PETG", "PETG", "Generic", null));
    }

    [Fact]
    public void The_colour_of_the_preset_is_taken_over()
    {
        OrcaFilaments.Parse("""{"name":"Rot","filament_type":["PLA"],"default_filament_colour":["#FF0000"]}""")!.ColorHex.Should().Be("#ff0000");
    }

    [Theory]
    [InlineData("kein json")]
    [InlineData("[]")]
    [InlineData("""{"name":"Prozess","layer_height":"0.2"}""")]
    public void Anything_else_is_no_preset(string text) => OrcaFilaments.Parse(text).Should().BeNull();

    [Fact]
    public void The_export_carries_material_colour_temperatures_and_price_and_can_be_read_again()
    {
        var (file, json) = OrcaFilaments.Export(Petg());

        file.Should().Be("Prusament PETG Blau.json");
        var preset = JsonNode.Parse(json)!.AsObject();
        preset["from"]!.GetValue<string>().Should().Be("User");
        preset["filament_type"]![0]!.GetValue<string>().Should().Be("PETG");
        preset["default_filament_colour"]![0]!.GetValue<string>().Should().Be("#1f4eaa");
        preset["nozzle_temperature"]![0]!.GetValue<string>().Should().Be("250");
        preset["hot_plate_temp"]![0]!.GetValue<string>().Should().Be("80");
        preset["filament_cost"]![0]!.GetValue<string>().Should().Be("25");
        preset["filament_density"]![0]!.GetValue<string>().Should().Be("1.27");
        OrcaFilaments.Parse(json).Should().Be(new OrcaPreset("Prusament PETG Blau", "PETG", "Prusament", "#1f4eaa"));
    }

    [Fact]
    public void Without_a_spool_the_export_uses_defaults()
    {
        var (_, json) = OrcaFilaments.Export(new Filament { OwnerId = Guid.NewGuid(), Material = "PLA", ColorName = "Weiß", ColorHex = "#ffffff" });

        JsonNode.Parse(json)!["nozzle_temperature"]![0]!.GetValue<string>().Should().Be("220");
    }

    [Fact]
    public void The_archive_has_one_file_per_filament_with_unique_names()
    {
        var bytes = OrcaFilaments.ExportAll([Petg(), Petg()]);

        using var zip = new ZipArchive(new MemoryStream(bytes));
        zip.Entries.Select(e => e.FullName).Should().BeEquivalentTo("Prusament PETG Blau.json", "Prusament PETG Blau (2).json");
    }

    [Fact]
    public void An_exported_archive_yields_its_filament_presets_and_ignores_everything_else()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in new[]
            {
                ("filament/PETG.json", """{"name":"PETG","filament_type":["PETG"]}"""),
                ("bundle_structure.json", """{"version":"1"}"""),
                ("process/p.json", """{"name":"0.2","layer_height":"0.2"}"""),
                ("readme.txt", "x"),
            })
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(text);
            }
        }

        OrcaFilaments.ReadArchive(buffer.ToArray()).Should().ContainSingle().Which.Should().Contain("PETG");
        OrcaFilaments.ReadArchive([1, 2, 3]).Should().BeEmpty();
    }
}
