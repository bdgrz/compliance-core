namespace Badger.Features.Processes.Processes;

/// <summary>Limits the driver applies to every process kind.</summary>
public sealed record ProcessDriverOptions
{
    /// <summary>
    ///     One day of sweeps: a waiting record is resumed once a minute, so a receiver that stays transient for 24 hours
    ///     is handed to an operator.
    /// </summary>
    public const int DefaultTransientAttemptLimit = 1440;

    /// <summary>Consecutive transient failures of one step before its process is quarantined.</summary>
    public int TransientAttemptLimit { get; init; } = DefaultTransientAttemptLimit;
}
