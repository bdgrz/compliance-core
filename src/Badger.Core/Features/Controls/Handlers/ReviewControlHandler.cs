using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Controls.Commands;
namespace Badger.Features.Controls.Handlers;

public sealed class ReviewControlHandler(ControlOperations operations, IAggregateReader reader,
    ControlActivationReleaseGate releaseGate)
    : IRequestHandler<ReviewControl>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviewControl> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Control decision requires a personal HTTP invocation.")));
        var request = context.Request;
        ControlPersonOwner? verifiedPerson = null;
        SeparationOfDutiesWaiverProof? waiver = null;
        return operations.ExecuteUnitAsync(context, request.TenantId, request.ProgramId, request.ControlId,
            request.CommandId, nameof(ReviewControl), request.ExpectedRevision,
            async (snapshot, actor, at, token) =>
            {
                if (!releaseGate.IsEnabled)
                    return Result.Failure(ControlActivationReleaseGate.Unavailable);
                if (snapshot.PendingTargetId is not { } target)
                    return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The control has no pending decision target."));
                verifiedPerson = null;
                if (snapshot.CurrentPersonOwner is { } designated)
                {
                    // The owner can be linked to another member after the designation recorded its snapshot.
                    var person = await reader.HydrateAsync(new Person(request.TenantId, designated.PersonId), token).ConfigureAwait(false);
                    if (person.IsCreated)
                        verifiedPerson = new ControlPersonOwner(designated.PersonId, person.LinkedMemberIds, designated.DesignationId);
                }
                var proof = await operations.ResolveWaiverAsync(request.TenantId, request.SeparationOfDutiesWaiverId,
                    actor.MemberId, request.ControlId, target, request.ExpectedRevision, SeparationOfDutiesActions.Review, at, token)
                    .ConfigureAwait(false);
                waiver = proof.IsSuccess ? proof.Value : null;
                return proof.IsSuccess ? Result.Success : Result.Failure(proof.Error!);
            },
            (rules, actor, at) => ControlOperations.Outcome(rules.Review(request.ProgramId, request.ExpectedRevision,
                request.CommandId, request.Outcome, request.Rationale, actor.MemberId, actor.Display, at, waiver,
                verifiedPerson)),
            null, () => waiver is null ? [] : [waiver], ct);
    }
}
