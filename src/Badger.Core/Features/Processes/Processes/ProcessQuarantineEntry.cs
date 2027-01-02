namespace Badger.Features.Processes.Processes;

/// <summary>What a quarantined record needs to continue: when it stopped and whether its abort was already running.</summary>
public sealed record ProcessQuarantineEntry(DateTimeOffset At, bool WhileAborting);
