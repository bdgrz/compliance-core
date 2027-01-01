using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPackages.Contracts;

/// <summary>The compact owner envelope shared by the closed set of manifest facts.</summary>
public interface IAuditPackageManifestFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid SubjectId { get; }
    Uuid ProgramId { get; }
    Uuid? ActorMemberId { get; }
    ImmutableContentRef? OperationResult { get; }
    long Revision { get; }
    long PackageVersion { get; }
    ImmutableContentRef Change { get; }
    DateTimeOffset OccurredAt { get; }
}
