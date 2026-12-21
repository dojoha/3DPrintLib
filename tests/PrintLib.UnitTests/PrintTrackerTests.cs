using PrintLib.Application.Gcode;
using PrintLib.Application.Printing;

namespace PrintLib.UnitTests;

public sealed class PrintTrackerTests
{
    private static readonly DateTime Start = new(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);

    private static PrinterObservation Seen(string state, int minutes, int percent = 0, string name = "Halter") =>
        new(state, name, name + ".gcode.3mf", percent, Start.AddMinutes(minutes));

    [Fact]
    public void A_print_seen_from_the_start_ends_once_with_its_start_time()
    {
        var tracker = new PrintTracker();
        tracker.Observe(Seen("IDLE", 0, name: string.Empty)).Should().Be((false, (PrintEnd?)null));

        tracker.Observe(Seen("RUNNING", 1)).Started.Should().BeTrue();
        tracker.Observe(Seen("RUNNING", 30, 50)).Started.Should().BeFalse();
        var (_, ended) = tracker.Observe(Seen("FINISH", 61, 100));

        ended.Should().NotBeNull();
        ended!.Succeeded.Should().BeTrue();
        ended.StartedAtUtc.Should().Be(Start.AddMinutes(1));
        ended.Percent.Should().Be(100);

        // The printer keeps saying FINISH until the next print.
        tracker.Observe(Seen("FINISH", 62, 100)).Ended.Should().BeNull();
    }

    [Fact]
    public void A_failed_print_ends_with_the_last_progress()
    {
        var tracker = new PrintTracker();
        tracker.Observe(Seen("IDLE", 0));
        tracker.Observe(Seen("RUNNING", 1));
        tracker.Observe(Seen("RUNNING", 20, 40));

        var ended = tracker.Observe(Seen("FAILED", 21, 0)).Ended;

        ended!.Succeeded.Should().BeFalse();
        ended.Percent.Should().Be(40);
    }

    [Fact]
    public void A_print_already_running_when_the_program_starts_has_no_known_start()
    {
        var tracker = new PrintTracker();

        tracker.Observe(Seen("RUNNING", 5, 30)).Started.Should().BeTrue();
        var ended = tracker.Observe(Seen("FINISH", 40, 100)).Ended;

        ended!.StartedAtUtc.Should().BeNull();
    }

    [Fact]
    public void A_pause_does_not_end_the_print_and_the_name_may_arrive_later()
    {
        var tracker = new PrintTracker();
        tracker.Observe(Seen("IDLE", 0));
        tracker.Observe(new PrinterObservation("RUNNING", string.Empty, string.Empty, 0, Start.AddMinutes(1))).Started.Should().BeTrue();
        tracker.Observe(Seen("PAUSE", 5, 10)).Started.Should().BeFalse();
        tracker.Observe(Seen("RUNNING", 6, 12)).Started.Should().BeFalse();

        tracker.Observe(Seen("FINISH", 30, 100)).Ended!.Name.Should().Be("Halter");
    }

    [Fact]
    public void A_new_name_while_printing_is_a_new_print()
    {
        var tracker = new PrintTracker();
        tracker.Observe(Seen("RUNNING", 1));

        tracker.Observe(Seen("RUNNING", 2, name: "Anderes")).Started.Should().BeTrue();
    }

    [Fact]
    public void An_aborted_print_books_only_its_share_and_a_missing_file_is_noted()
    {
        var report = new GcodeUsageReport(
            [new FilamentUsage(1, "PLA", "#ff0000", 1.24m, 1.75m, 1000, null, 10m, 0.5m, 1000, 1000, new Dictionary<string, decimal>())],
            3600,
            100,
            true);
        var end = new PrintEnd("Halter", "Halter.gcode.3mf", false, 40, Start, Start.AddMinutes(20));

        var print = PrinterPrints.Create("SERIAL", end, report);
        var without = PrinterPrints.Create("SERIAL", end, null);

        print.Lines.Single().PerCopyGrams.Should().Be(4m);
        print.Lines.Single().PerCopyCost.Should().Be(0.2m);
        print.Note.Should().Contain("40 %");
        print.PrintSeconds.Should().Be(1200);
        without.Lines.Should().BeEmpty();
        without.Note.Should().Contain("nicht ermittelt");
    }
}
