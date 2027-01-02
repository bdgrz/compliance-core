using Cntryl.Portia;

namespace Badger.Features.Processes.Models;

/// <summary>A process that stopped and waits for an operator. The version names this exact quarantine.</summary>
public sealed record QuarantinedProcessView(string ProcessKind, string Realm, Uuid RootOperationId, Uuid SourceId,
    long QuarantinedVersion, DateTimeOffset? QuarantinedAt, int Attempts, string? Reason);
