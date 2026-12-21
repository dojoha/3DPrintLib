using System.IO.Compression;
using System.Text;
using FluentAssertions;
using PrintLib.Application.Gcode;

namespace PrintLib.UnitTests;

public sealed class GcodeUsageTests
{
    private static GcodeUsageReport Read(string gcode) => GcodeUsageReader.Read(new StringReader(gcode));

    [Fact]
    public void Relative_extrusion_pays_back_retractions_before_it_counts_material()
    {
        var report = Read("""
            ; filament_diameter: 1.75
            ; filament_density: 1.27
            M83
            ; FEATURE: Custom
            G1 E10
            ; FEATURE: Outer wall
            G1 X1 Y1 E2
            G1 E-1
            G1 E1
            G1 X2 E3 ; move
            """);

        var use = report.Filaments.Should().ContainSingle().Subject;
        use.ComputedMillimetres.Should().Be(5);
        use.ComputedMillimetresWithPrime.Should().Be(15);
        use.Features["Outer wall"].Should().Be(5);
        use.Features["Custom"].Should().Be(10);
        report.HasFooter.Should().BeFalse();
    }

    [Fact]
    public void Absolute_extrusion_follows_the_position_and_G92()
    {
        var report = Read("""
            M82
            G92 E0
            ; FEATURE: Outer wall
            G1 X1 E2
            G1 E1
            G1 E2
            G1 E5
            G92 E0
            G1 E4
            """);

        // 2, then a retraction of 1 that is paid back by the next 1, then 3, then 4 after the reset.
        report.Filaments.Single().ComputedMillimetres.Should().Be(9);
    }

    [Fact]
    public void Without_footer_the_weight_comes_from_the_count_with_diameter_and_density_of_the_header()
    {
        var report = Read("""
            ; filament_diameter: 1.75
            ; filament_density: 1.27
            ; filament_type = PETG
            ; filament_colour = #FF8800
            M83
            ; FEATURE: Sparse infill
            G1 X1 E1000
            """);

        var use = report.Filaments.Single();
        report.HasFooter.Should().BeFalse();
        use.FooterMillimetres.Should().BeNull();
        use.Type.Should().Be("PETG");
        use.ColorHex.Should().Be("#FF8800");
        use.Millimetres.Should().Be(1000);
        use.BestGrams.Should().BeApproximately(3.054m, 0.01m);
    }

    [Fact]
    public void The_footer_of_several_filaments_gives_one_value_per_filament()
    {
        var report = Read("""
            ; total layer number: 163
            ; total estimated time: 1h 12m 3s
            ; filament_type = PLA;PETG
            ; filament_colour = #FF0000;#00FF00
            ; filament_density: 1.24,1.27
            ; filament_diameter: 1.75,1.75
            M83
            ; FEATURE: Outer wall
            G1 E100
            T1
            G1 E200
            ; filament used [mm] = 100.50, 200.25
            ; filament used [cm3] = 0.24, 0.48
            ; filament used [g] = 1.20, 2.40
            ; filament cost = 0.03, 0.06
            """);

        report.HasFooter.Should().BeTrue();
        report.PrintSeconds.Should().Be(4323);
        report.Layers.Should().Be(163);
        report.Filaments.Select(f => (f.Slot, f.Type, f.FooterMillimetres, f.FooterGrams, f.FooterCost, f.ComputedMillimetres))
            .Should().Equal((1, "PLA", 100.50m, 1.20m, 0.03m, 100m), (2, "PETG", 200.25m, 2.40m, 0.06m, 200m));
        report.Filaments[0].Millimetres.Should().Be(100.50m);
        report.Filaments[0].Deviates.Should().BeFalse();
    }

    [Fact]
    public void A_difference_of_more_than_two_percent_is_flagged()
    {
        var report = Read("""
            ; filament used [mm] = 1000
            M83
            ; FEATURE: Outer wall
            G1 E1100
            """);

        report.Filaments.Single().Deviates.Should().BeTrue();
    }

    [Fact]
    public void The_Bambu_header_spelling_is_read_too()
    {
        var report = Read("""
            ; total filament length [mm] : 8647.74
            ; total filament weight [g] : 26.42
            ; estimated printing time (normal mode) = 2h 5m 10s
            ; filament_type = PETG
            """);

        report.Filaments.Single().FooterGrams.Should().Be(26.42m);
        report.PrintSeconds.Should().Be(7510);
    }

    [Fact]
    public void A_sliced_project_gives_the_G_code_of_the_first_plate()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("Metadata/plate_1.gcode");
            using var writer = new StreamWriter(entry.Open(), Encoding.ASCII);
            writer.Write("; filament used [g] = 3.5\nM83\n; FEATURE: Outer wall\nG1 E50\n");
        }

        buffer.Position = 0;
        var report = GcodeUsageReader.Read(buffer, "Teil.gcode.3mf");

        report.Filaments.Single().FooterGrams.Should().Be(3.5m);
        report.Filaments.Single().ComputedMillimetres.Should().Be(50);
    }

    [Fact]
    public void A_project_without_G_code_is_rejected()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.CreateEntry("3D/3dmodel.model");
        }

        buffer.Position = 0;
        var read = () => GcodeUsageReader.Read(buffer, "Teil.3mf");
        read.Should().Throw<InvalidDataException>();
    }
}
