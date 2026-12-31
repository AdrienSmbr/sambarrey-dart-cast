using SambarreyDart.Cast;
using SambarreyDart.Cast.Discovery;
using SambarreyDart.Presentation.Scoreboard;
using static SambarreyDart.Presentation.Tests.Scoreboard.ScoreboardHarness;

namespace SambarreyDart.Presentation.Tests.Scoreboard;

public sealed class CastPanelTests
{
    private static readonly CastDevice Salon = new("salon", "Télé du salon", "192.0.2.10");
    private static readonly CastDevice Garage = new("garage", "Garage", "192.0.2.11");

    private readonly RecordingCast _cast = new();
    private readonly CastPanel _panel;

    public CastPanelTests() => _panel = new CastPanel(_cast);

    [Fact]
    public async Task Tvs_appear_during_the_search_and_the_last_one_only_once()
    {
        SynchronizationContext.SetSynchronizationContext(new InlineContext());
        _cast.LastDevice = Salon;
        _cast.Devices.AddRange([Garage, Salon]);
        _panel.Open();
        Assert.Equal(Salon, _panel.LastDevice);
        Assert.True(_panel.IsSearching);
        Assert.Equal([Garage], _panel.Others);

        _cast.SearchEnd.SetResult();
        await WaitForAsync(() => !_panel.IsSearching);
        Assert.Equal([Garage], _panel.Others);
    }

    [Fact]
    public async Task Connecting_closes_the_window()
    {
        _panel.Open();
        await _panel.ConnectAsync(Salon);
        Assert.False(_panel.IsOpen);
        Assert.False(_panel.IsSearching);
    }

    [Fact]
    public async Task A_failure_names_the_tv_and_a_cancel_stays_silent()
    {
        _panel.Open();
        _cast.Answer = _ => CastConnectionState.Error;
        await _panel.ConnectAsync(Salon);
        Assert.StartsWith("Connexion impossible à Télé du salon.", _panel.Error);
        Assert.True(_panel.IsOpen);

        _cast.Answer = _ => CastConnectionState.Disconnected;
        await _panel.ConnectAsync(Garage);
        Assert.Null(_panel.Error);
    }

    [Theory]
    [InlineData(" 192.168.1.20 ", "192.168.1.20")]
    [InlineData("192,168,1,20", "192.168.1.20")]
    [InlineData("192.168.1", null)]
    [InlineData("300.1.1.1", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Addresses_are_checked(string? text, string? expected) => Assert.Equal(expected, CastPanel.ParseAddress(text));

    [Fact]
    public async Task A_wrong_address_is_explained_and_a_right_one_connects()
    {
        _panel.Open();
        _panel.ManualAddress = "salon";
        await _panel.ConnectManuallyAsync();
        Assert.NotNull(_panel.Error);

        _panel.ManualAddress = "192.0.2.30";
        await _panel.ConnectManuallyAsync();
        Assert.Equal("Télé 192.0.2.30", _cast.DeviceName);
        Assert.False(_panel.IsOpen);
    }
}
