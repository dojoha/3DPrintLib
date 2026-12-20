using System.Text;
using PrintLib.Application.Printing;
using PrintLib.Infrastructure.Printing;

namespace PrintLib.UnitTests;

public sealed class PrinterStatusTests
{
    private readonly BambuReport _report = new();

    private PrinterState? Apply(string json) => _report.Apply(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void CollectsTemperaturesTimesAndSpeedAcrossPartialReports()
    {
        Apply("""{"print":{"gcode_state":"RUNNING","subtask_name":"PL-1","mc_percent":12,"mc_remaining_time":75,"layer_num":10,"total_layer_num":200}}""");
        Apply("""{"print":{"nozzle_temper":219.76,"nozzle_target_temper":220,"bed_temper":60,"bed_target_temper":60,"spd_lvl":2,"wifi_signal":"-48dBm"}}""");

        var status = _report.Status;

        status.GcodeState.Should().Be("RUNNING");
        status.Percent.Should().Be(12);
        status.RemainingMinutes.Should().Be(75);
        (status.Layer, status.TotalLayers).Should().Be((10, 200));
        status.NozzleTemperature.Should().Be(219.8m);
        (status.NozzleTarget, status.BedTemperature, status.BedTarget).Should().Be((220m, 60m, 60m));
        status.SpeedLevel.Should().Be(2);
        status.WifiSignal.Should().Be("-48dBm");
        status.IsPrinting.Should().BeTrue();
    }

    [Fact]
    public void ReadsTheTraysOfTheFilamentChangerAndKeepsWhatLaterReportsLeaveOut()
    {
        Apply("""
            {"print":{"gcode_state":"IDLE","ams":{"tray_now":"1","ams":[{"id":"0","tray":[
              {"id":"0","tray_type":"PLA","tray_color":"FF0000FF","remain":80},
              {"id":"1","tray_type":"PETG","tray_color":"00FF00FF","remain":-1}]}]}}}
            """);
        Apply("""{"print":{"ams":{"ams":[{"id":"0","tray":[{"id":"0","remain":55}]}]}}}""");

        var trays = _report.Status.Trays;

        trays.Should().HaveCount(2);
        trays[0].Should().Be(new AmsTray(1, "PLA", "#ff0000", 55, false));
        trays[1].Should().Be(new AmsTray(2, "PETG", "#00ff00", null, true));
    }

    [Fact]
    public void TheExternalSpoolIsNoTray()
    {
        Apply("""{"print":{"gcode_state":"IDLE","ams":{"tray_now":"254","ams":[{"id":"0","tray":[{"id":"0","tray_type":"PLA","tray_color":"FFFFFFFF","remain":100}]}]}}}""");

        _report.Status.Trays.Should().ContainSingle().Which.Active.Should().BeFalse();
    }

    [Fact]
    public void TheErrorCodeBelongsToTheJobItCameWith()
    {
        Apply("""{"print":{"gcode_state":"RUNNING","subtask_name":"PL-1","print_error":0}}""");
        Apply("""{"print":{"gcode_state":"FAILED","print_error":83902476}}""")
            .Should().Be(new PrinterState("FAILED", "PL-1", 0, 83902476));

        Apply("""{"print":{"gcode_state":"RUNNING","subtask_name":"PL-2"}}""")!.ErrorCode.Should().Be(0);
    }

    [Theory]
    [InlineData(null, "RUNNING", null)]
    [InlineData("", "FINISH", null)]
    [InlineData("RUNNING", "RUNNING", null)]
    [InlineData("RUNNING", "FINISH", PrintEventKind.Finished)]
    [InlineData("PAUSE", "FINISH", PrintEventKind.Finished)]
    [InlineData("RUNNING", "FAILED", PrintEventKind.Failed)]
    [InlineData("RUNNING", "PAUSE", PrintEventKind.Paused)]
    [InlineData("PAUSE", "RUNNING", null)]
    [InlineData("FINISH", "IDLE", null)]
    [InlineData("FINISH", "FAILED", null)]
    public void MeansAnEventOnlyWhenAPrintWasWorking(string? before, string now, PrintEventKind? expected) =>
        PrintEvents.Detect(before, now).Should().Be(expected);

    [Fact]
    public void WritesTheErrorCodeLikeTheDocumentation() =>
        PrintEvents.FormatError(83902476).Should().Be("0500_400C");

    [Fact]
    public void WritesTheMessageWithoutTheCodeOfTheJob()
    {
        var failed = new PrintEvent(PrintEventKind.Failed, "PL-0A1B2C3D_Halter.gcode.3mf", 83902476, DateTime.UtcNow);

        WebhookNotifier.Message(failed, "de").Should().Be("Druck fehlgeschlagen: Halter.gcode.3mf (Fehler 0500_400C)");
        WebhookNotifier.Message(failed with { Kind = PrintEventKind.Finished }, "en").Should().Be("Print finished: Halter.gcode.3mf");
    }

    [Fact]
    public void TheStoreKeepsTheLatestStatusUntilTheConnectionIsLost()
    {
        var store = new PrinterStatusStore(TimeProvider.System);
        Apply("""{"print":{"gcode_state":"RUNNING"}}""");

        store.Publish(_report.Status);
        store.Status!.GcodeState.Should().Be("RUNNING");
        store.Record(PrintEventKind.Finished, "x", 0).Kind.Should().Be(PrintEventKind.Finished);

        store.Clear();
        store.Status.Should().BeNull();
        store.LastEvent.Should().NotBeNull();
    }
}
