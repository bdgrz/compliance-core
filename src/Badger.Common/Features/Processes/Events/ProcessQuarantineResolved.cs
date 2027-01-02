using Badger.Features.AccessControl.Models;
using Cntryl.Portia;

namespace Badger.Features.Processes.Events;

/// <summary>An operator decided how one exact quarantine of a process ends.</summary>
[Discriminator("bdgrz.process.quarantine.resolved", 1)]
public sealed record ProcessQuarantineResolved(Uuid ResolutionId, string ProcessKind, string Realm, Uuid RootOperationId,
    Uuid SourceId, long QuarantinedVersion, string Resolution, string Reason, ActorReference ResolvedBy,
    DateTimeOffset ResolvedAt) : DomainEvent;
