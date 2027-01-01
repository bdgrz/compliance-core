using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     One nonattest service appended to the complete history of a client. The complete <see cref="NonattestServiceView" />
///     is immutable content; <paramref name="Revision" /> is the service epoch after this service. The service record
///     identity is <paramref name="OperationId" />.
/// </summary>
[Discriminator("bdgrz.independence.service.recorded", 1)]
public sealed record NonattestServiceRecorded(Uuid TenantId, Uuid OperationId, ImmutableContentRef ServiceContent,
    OperationProvenance Operation, ulong Revision, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
