using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     Amends the date range of an open Type II period. <paramref name="CommandId" /> is the logical operation
///     identity and the amendment identity; <paramref name="ExpectedRevision" /> is the period's logical revision.
///     The old and the new range are both held by the calendar until the period applies the amendment.
/// </summary>
[Discriminator("bdgrz.operations.amend-type-iiobservation-period", 1)]
public sealed record AmendTypeIIObservationPeriod(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid PeriodId,
    long ExpectedRevision, DateOnly? PeriodStart, DateOnly? PeriodEnd, string AmendmentReason)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
