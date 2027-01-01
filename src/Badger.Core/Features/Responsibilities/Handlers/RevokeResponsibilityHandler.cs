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
namespace Badger.Features.Responsibilities.Handlers;

public sealed class RevokeResponsibilityHandler(IResponsibilityScopeValidator scopeValidator,
    ControlOperations controls, CommitmentOperations commitments, BoundaryOperations boundaries) : IRequestHandler<RevokeResponsibility>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RevokeResponsibility> context, CancellationToken ct) => context.Request.RecordType switch
    {
        SeparationOfDutiesRecordTypes.Control => controls.RevokeResponsibilityAsync(context, scopeValidator, ct),
        SeparationOfDutiesRecordTypes.Commitment => commitments.RevokeResponsibilityAsync(context, scopeValidator, ct),
        SeparationOfDutiesRecordTypes.Boundary => boundaries.RevokeResponsibilityAsync(context, scopeValidator, ct),
        _ => ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation, "The responsibility record type is not supported."))),
    };
}
