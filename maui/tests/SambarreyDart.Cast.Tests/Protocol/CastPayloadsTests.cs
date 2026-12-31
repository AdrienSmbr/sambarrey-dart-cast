using SambarreyDart.Cast.Protocol;

namespace SambarreyDart.Cast.Tests.Protocol;

public class CastPayloadsTests
{
    [Fact]
    public void Messages_de_controle_au_format_attendu_par_le_Chromecast()
    {
        Assert.Equal("{\"type\":\"PING\"}", CastPayloads.Ping);
        Assert.Equal("{\"type\":\"PONG\"}", CastPayloads.Pong);
        Assert.Equal("{\"type\":\"CLOSE\"}", CastPayloads.Close);
        Assert.Equal("{\"type\":\"CONNECT\",\"origin\":{},\"userAgent\":\"SambarreyDart\"}", CastPayloads.Connect("SambarreyDart"));
        Assert.Equal("{\"type\":\"GET_STATUS\",\"requestId\":7}", CastPayloads.GetStatus(7));
        Assert.Equal("{\"type\":\"LAUNCH\",\"appId\":\"05B8B88B\",\"requestId\":8}", CastPayloads.Launch("05B8B88B", 8));
        Assert.Equal("{\"type\":\"STOP\",\"sessionId\":\"abc-123\",\"requestId\":9}", CastPayloads.Stop("abc-123", 9));
    }

    [Fact]
    public void Lit_un_RECEIVER_STATUS_complet()
    {
        // Au format d'un vrai Chromecast, champs sans intérêt pour nous compris : ils doivent être ignorés.
        const string payload = """
            {"requestId":2,"status":{"applications":[{"appId":"05B8B88B","appType":"WEB","displayName":"SambarreyDart",
            "iconUrl":"","isIdleScreen":false,"launchedFromCloud":false,
            "namespaces":[{"name":"urn:x-cast:com.google.cast.debugoverlay"},{"name":"urn:x-cast:com.sambarrey.dart"}],
            "sessionId":"7d2a1b4c-0f6e-4a53-9d1c-2f8e6b7a9c10","statusText":"","transportId":"7d2a1b4c-0f6e-4a53-9d1c-2f8e6b7a9c10",
            "universalAppId":"05B8B88B"}],"userEq":{},"volume":{"controlType":"attenuation","level":1.0,"muted":false,"stepInterval":0.05}},
            "type":"RECEIVER_STATUS"}
            """;

        var control = CastPayloads.ParseControl(payload);

        Assert.NotNull(control);
        Assert.Equal("RECEIVER_STATUS", control.Type);
        Assert.Equal(2, control.RequestId);
        var application = Assert.Single(control.Status!.Applications);
        Assert.Equal("05B8B88B", application.AppId);
        Assert.Equal("7d2a1b4c-0f6e-4a53-9d1c-2f8e6b7a9c10", application.SessionId);
        Assert.Equal("7d2a1b4c-0f6e-4a53-9d1c-2f8e6b7a9c10", application.TransportId);
        Assert.Equal("SambarreyDart", application.DisplayName);
        Assert.Equal(
            new[] { "urn:x-cast:com.google.cast.debugoverlay", "urn:x-cast:com.sambarrey.dart" },
            application.Namespaces);
        Assert.Same(application, control.Status.FindApplication("05b8b88b"));
        Assert.Null(control.Status.FindApplication("CC1AD845"));
        Assert.True(control.Status.HasSession("7d2a1b4c-0f6e-4a53-9d1c-2f8e6b7a9c10"));
        Assert.False(control.Status.HasSession("autre"));
    }

    [Fact]
    public void Etat_sans_application_quand_la_tele_est_en_veille()
    {
        var control = CastPayloads.ParseControl(
            "{\"requestId\":1,\"status\":{\"volume\":{\"level\":1.0,\"muted\":false}},\"type\":\"RECEIVER_STATUS\"}");

        Assert.NotNull(control);
        Assert.Empty(control.Status!.Applications);
    }

    [Fact]
    public void Lit_un_LAUNCH_ERROR()
    {
        var control = CastPayloads.ParseControl("{\"reason\":\"NOT_FOUND\",\"requestId\":3,\"type\":\"LAUNCH_ERROR\"}");

        Assert.NotNull(control);
        Assert.Equal("LAUNCH_ERROR", control.Type);
        Assert.Equal("NOT_FOUND", control.Reason);
        Assert.Equal(3, control.RequestId);
        Assert.Null(control.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pas du json")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"requestId\":1}")]
    [InlineData("{\"type\":12}")]
    public void Un_message_illisible_est_ignore_sans_exception(string? payload)
    {
        Assert.Null(CastPayloads.ParseControl(payload));
    }
}
