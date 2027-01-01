using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
namespace Badger.Features.Examinations.Handlers;

/// <summary>Records an exact-version CEO/CISO decision using current member and RBAC authority.</summary>
public sealed class ApproveManagementAssertionHandler(IAggregateExecutor executor,
    IAggregateReader reader, ManagementExecutiveAuthority executiveAuthority, TimeProvider clock)
    : IRequestHandler<ApproveManagementAssertion>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ApproveManagementAssertion> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var memberId, out var display) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Management assertion approval requires a personal HTTP actor."));
        if (request.Version is <= 0 or > int.MaxValue)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Select a valid management assertion version."));

        var assertion = await reader.HydrateAsync(new ManagementAssertion(request.TenantId,
            request.ProgramId, request.AssertionId), ct).ConfigureAwait(false);
        if (assertion.Current?.CurrentVersion is not { } currentVersion)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The management assertion was not found."));

        var role = await executiveAuthority.ResolveSignerRoleAsync(request.TenantId,
            request.ProgramId, userId, memberId, currentVersion.Content.Signers, ct)
            .ConfigureAwait(false);
        if (role is null)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Approval requires one current program grant matching the actor's named CEO or CISO signer role."));

        var expectedRevision = assertion.Revision;
        return await executor.ExecuteAsync(new ManagementAssertion(request.TenantId,
                request.ProgramId, request.AssertionId), aggregate =>
                CommandFailureRequestAdapter.ToOutcome(aggregate.Approve(expectedRevision,
                    (int)request.Version, request.Outcome, request.Rationale, memberId, role,
                    display, clock.GetUtcNow())), context, ct).ConfigureAwait(false);
    }
}
