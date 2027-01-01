using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Events;

/// <summary>
///     An assurance report was recorded as the first revision of its own owner. The complete
///     <see cref="AssuranceReportContent" /> is immutable content; <paramref name="RequestId" /> is the report id,
///     the logical identity of the creation.
/// </summary>
[Discriminator("bdgrz.provider.assurance_report.recorded", 1)]
public sealed record AssuranceReportRecorded(Uuid TenantId, Uuid ReportId, Uuid ProviderId, Uuid RequestId,
    ImmutableContentRef ContentContent, long ProviderRevision, ActorReference Actor, DateTimeOffset RecordedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
