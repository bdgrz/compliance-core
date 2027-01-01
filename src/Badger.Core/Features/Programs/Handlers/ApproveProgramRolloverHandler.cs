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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Services;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Providers.Handlers;
namespace Badger.Features.Programs.Handlers;

/// <summary>Records an exact-version rollover decision using current member and scoped authority.</summary>
public sealed class ApproveProgramRolloverHandler(IAggregateExecutor executor,
    IAggregateReader reader, ProgramRolloverApproverAuthority approverAuthority,
    TimeProvider clock) : IRequestHandler<ApproveProgramRollover>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ApproveProgramRollover> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var memberId, out var display) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Program rollover approval requires a personal HTTP actor."));
        if (request.Version is <= 0 or > int.MaxValue)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Select a valid program rollover version."));

        var rollover = await reader.HydrateAsync(new ProgramRollover(request.TenantId,
            request.ProgramId, request.RolloverId), ct).ConfigureAwait(false);
        if (rollover.Current?.CurrentVersion is not { } currentVersion)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The program rollover was not found."));
        if (request.Version != currentVersion.Version)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The selected program rollover version is no longer current."));

        var role = await approverAuthority.ResolveRoleAsync(request.TenantId, request.ProgramId,
            userId, memberId, ct).ConfigureAwait(false);
        if (role is null)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Approval requires current program-management permission and one unambiguous Compliance Lead, CEO, or CISO authority."));

        return await executor.ExecuteAsync(new ProgramRollover(request.TenantId,
                request.ProgramId, request.RolloverId), aggregate =>
                CommandFailureRequestAdapter.ToOutcome(aggregate.Approve(rollover.Revision,
                    request.Decision, request.Rationale, memberId, role, display,
                    clock.GetUtcNow())), context, ct).ConfigureAwait(false);
    }
}
