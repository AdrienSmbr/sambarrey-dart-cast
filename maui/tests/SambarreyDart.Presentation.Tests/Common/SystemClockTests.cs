using SambarreyDart.Presentation.Common;

namespace SambarreyDart.Presentation.Tests.Common;

public class SystemClockTests
{
    [Fact]
    public void L_horloge_systeme_donne_l_heure_courante_en_millisecondes()
    {
        IClock clock = SystemClock.Instance;

        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var now = clock.NowMs;
        var after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        Assert.InRange(now, before, after);
    }
}
