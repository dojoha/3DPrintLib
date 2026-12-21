using PrintLib.Application.Common;
using PrintLib.Application.Printing;

namespace PrintLib.UnitTests;

public sealed class PrinterSettingsTests
{
    private PrinterConfig? _saved;
    private PrinterConfig? _tested;
    private int _changed;
    private PrinterConfig _environment = new(string.Empty, string.Empty, string.Empty, string.Empty);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private PrinterSettingsService Service()
    {
        var (store, storeHandlers) = Stub.Of<IPrinterSettingsStore>();
        storeHandlers.Handlers["LoadAsync"] = _ => Task.FromResult(_saved);
        storeHandlers.Handlers["SaveAsync"] = a =>
        {
            _saved = (PrinterConfig)a[0]!;
            return Task.CompletedTask;
        };
        var (tester, testerHandlers) = Stub.Of<IPrinterTester>();
        testerHandlers.Handlers["TestAsync"] = a =>
        {
            _tested = (PrinterConfig)a[0]!;
            return Task.FromResult(new PrinterTestResult(new PrinterTestStep(true, string.Empty), new PrinterTestStep(true, string.Empty), "IDLE", 3));
        };
        var (runtime, runtimeHandlers) = Stub.Of<IPrinterRuntime>();
        runtimeHandlers.Handlers["get_Environment"] = _ => _environment;
        runtimeHandlers.Handlers["NotifyChanged"] = _ =>
        {
            _changed++;
            return null;
        };
        return new PrinterSettingsService(store, tester, runtime);
    }

    [Fact]
    public async Task Saving_stores_the_values_and_tells_the_watching_to_connect_anew()
    {
        await Service().SaveAsync(new PrinterSettingsRequest(" 10.0.0.5 ", "0300ABCDEF", "12345678", "me@example.org"), Token);

        _saved.Should().Be(new PrinterConfig("10.0.0.5", "0300ABCDEF", "12345678", "me@example.org"));
        _changed.Should().Be(1);
    }

    [Fact]
    public async Task An_empty_access_code_keeps_the_saved_one_and_the_view_never_shows_it()
    {
        _saved = new PrinterConfig("10.0.0.5", "0300ABCDEF", "12345678", string.Empty);
        var service = Service();

        await service.SaveAsync(new PrinterSettingsRequest("10.0.0.6", "0300ABCDEF", null, string.Empty), Token);

        _saved!.AccessCode.Should().Be("12345678");
        _saved.Host.Should().Be("10.0.0.6");
        var view = await service.GetAsync(Token);
        view.HasAccessCode.Should().BeTrue();
        view.Source.Should().Be("ui");
    }

    [Fact]
    public async Task Without_saved_values_the_view_shows_those_of_the_env_file()
    {
        _environment = new PrinterConfig("10.0.0.9", "SERIAL01", "abcd1234", string.Empty);

        var view = await Service().GetAsync(Token);

        view.Should().Be(new PrinterSettingsView("10.0.0.9", "SERIAL01", true, string.Empty, "env"));
        (await Service().TestAsync(new PrinterSettingsRequest("10.0.0.9", "SERIAL01", null, string.Empty), Token)).FileCount.Should().Be(3);
        _tested!.AccessCode.Should().Be("abcd1234");
    }

    [Theory]
    [InlineData("http://10.0.0.5", "0300ABCDEF", "12345678", "printerHost")]
    [InlineData("10.0.0.5", "bad serial", "12345678", "printerSerial")]
    [InlineData("10.0.0.5", "0300ABCDEF", "12 34", "printerCode")]
    public async Task Invalid_values_are_rejected_before_anything_is_saved(string host, string serial, string code, string expected)
    {
        var save = () => Service().SaveAsync(new PrinterSettingsRequest(host, serial, code, string.Empty), Token);

        (await save.Should().ThrowAsync<AppException>()).Which.Code.Should().Be(expected);
        _saved.Should().BeNull();
    }

    [Fact]
    public async Task A_test_without_complete_values_is_refused()
    {
        var test = () => Service().TestAsync(new PrinterSettingsRequest("10.0.0.5", string.Empty, null, string.Empty), Token);

        (await test.Should().ThrowAsync<AppException>()).Which.Code.Should().Be("printerIncomplete");
    }
}
