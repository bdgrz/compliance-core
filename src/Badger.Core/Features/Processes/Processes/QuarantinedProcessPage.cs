namespace Badger.Features.Processes.Processes;

/// <summary>One bounded page of quarantined records of one process kind.</summary>
public sealed record QuarantinedProcessPage(IReadOnlyList<ProcessRecord> Records, string? Cursor);
