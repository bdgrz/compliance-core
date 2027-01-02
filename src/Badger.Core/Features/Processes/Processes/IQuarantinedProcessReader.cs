namespace Badger.Features.Processes.Processes;

/// <summary>Finds quarantined process records for operators.</summary>
public interface IQuarantinedProcessReader
{
    /// <summary>
    ///     Reads quarantined records of one kind after <paramref name="after"/>, in storage order. The cursor is null when
    ///     the kind is exhausted.
    /// </summary>
    /// <exception cref="FormatException">The cursor was not produced by this reader.</exception>
    Task<QuarantinedProcessPage> ScanQuarantinedAsync(string processKind, string? after, int limit,
        CancellationToken ct = default);
}
