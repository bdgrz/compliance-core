using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPackages.Events;

/// <summary>Freezes an exact personal external-handoff attestation before independent historical materialization.</summary>
[Discriminator("bdgrz.audit-package-manifest.audit-package-delivery-admitted", 1)]
public sealed record AuditPackageDeliveryAdmitted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid TenantId, Uuid SubjectId,
    Uuid ProgramId, long PackageVersion, DateTimeOffset OccurredAt, Uuid? ActorMemberId)
    : DomainEvent, IAuditPackageManifestFact
{
    ImmutableContentRef IAuditPackageManifestFact.Change => Intent;
}
