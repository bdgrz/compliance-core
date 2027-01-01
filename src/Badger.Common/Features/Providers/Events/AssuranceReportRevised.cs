using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     An assurance report was revised at the expected revision of its own owner; the provider cannot change. The
///     complete revised <see cref="AssuranceReportContent" /> is immutable content and
///     <paramref name="RequestId" /> is the command id of the revision.
/// </summary>
[Discriminator("bdgrz.provider.assurance_report.revised", 1)]
public sealed record AssuranceReportRevised(Uuid TenantId, Uuid ReportId, Uuid ProviderId, Uuid RequestId,
    long Revision, ImmutableContentRef ContentContent, long ProviderRevision, ActorReference Actor,
    DateTimeOffset RecordedAt, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
