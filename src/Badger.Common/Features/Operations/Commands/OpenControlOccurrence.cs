using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Operations.Commands;

/// <summary>
///     Records that an event-driven or ad hoc control performance is due. The occurrence identity derives from the
///     tenant, program, control and <paramref name="BusinessWindow" /> only; <paramref name="CommandId" />
///     distinguishes authored attempts, and a trigger or date never creates a second occurrence for one window.
///     <paramref name="ExpectedRevision" /> is the occurrence's logical revision, zero when it is not materialized.
/// </summary>
[Discriminator("bdgrz.control.occurrence.open", 2)]
public sealed record OpenControlOccurrence(Uuid TenantId, Uuid ProgramId, Uuid ControlId, string Trigger,
    DateOnly OccurredOn, long ExpectedRevision, Uuid CommandId, ControlBusinessWindow BusinessWindow)
    : IRequest<ControlOccurrenceView>, IControlOperationRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
