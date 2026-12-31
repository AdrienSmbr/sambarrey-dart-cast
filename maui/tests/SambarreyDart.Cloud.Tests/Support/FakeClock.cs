namespace SambarreyDart.Cloud.Tests.Support;

/// <summary>Horloge réglable à la main, pour faire expirer un jeton sans attendre une heure.</summary>
internal sealed class FakeClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan duration) => Now += duration;
}
