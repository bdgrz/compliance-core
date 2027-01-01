using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

/// <summary>A terminal failure of a batch. Existing native business fact, rehomed on the batch.</summary>
[Discriminator("bdgrz.application_import.failed", 2)]
public sealed record ApplicationImportFailed(Uuid TenantId, string SourceKey, string SourceNamespace,
    Uuid BatchId, long Revision, string PlanSha256, Uuid? RowId, string FailureCode,
    DateTimeOffset FailedAt, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
