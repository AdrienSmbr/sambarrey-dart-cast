using System.Diagnostics;

namespace SambarreyDart.Cast.Tests.Support;

/// <summary>Attentes actives des tests : on attend un état observable, jamais une durée fixe.</summary>
internal static class Wait
{
    public static async Task UntilAsync(Func<bool> condition, string description, int timeoutMs = 8000)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.ElapsedMilliseconds > timeoutMs)
            {
                Assert.Fail($"Condition jamais remplie en {timeoutMs} ms : {description}");
            }

            await Task.Delay(10);
        }
    }
}
