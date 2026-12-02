namespace Bdgrz.Compliance.Tests.Testing;

/// <summary>Provides a controllable UTC clock for process fixtures.</summary>
sealed class SharedManualClock(DateTimeOffset now) : TimeProvider
{
    DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
