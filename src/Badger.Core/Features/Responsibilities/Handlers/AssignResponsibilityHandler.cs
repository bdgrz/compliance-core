using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Models;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Responsibilities.Handlers;

public sealed class AssignResponsibilityHandler(ITenantMembershipDirectoryReader memberships,
    IResponsibilityScopeValidator scopeValidator, ControlOperations controls, CommitmentOperations commitments, BoundaryOperations boundaries)
    : IRequestHandler<AssignResponsibility>
{
    public ValueTask<Result> HandleAsync(IRequestContext<AssignResponsibility> context, CancellationToken ct) => context.Request.RecordType switch
    {
        SeparationOfDutiesRecordTypes.Control => controls.AssignResponsibilityAsync(context, memberships, scopeValidator, ct),
        SeparationOfDutiesRecordTypes.Commitment => commitments.AssignResponsibilityAsync(context, memberships, scopeValidator, ct),
        SeparationOfDutiesRecordTypes.Boundary => boundaries.AssignResponsibilityAsync(context, memberships, scopeValidator, ct),
        _ => ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation, "The responsibility record type is not supported."))),
    };
}
