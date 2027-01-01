using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Exports.Models;
namespace Badger.Features.Exports.Events;

/// <summary>Records the ClientExportBuildFailed domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.exports.client-export-build-failed", 2)]
public sealed record ClientExportBuildFailed(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    ClientExportView State,
    DateTimeOffset OccurredAt) : DomainEvent;
