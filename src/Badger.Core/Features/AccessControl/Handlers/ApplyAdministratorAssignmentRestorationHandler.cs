using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Assigns the administrators team for the restoration or first registration a guard fact admitted, at the
///     revision and generation it pinned. It waits behind an earlier unfinished removal of the same assignment, and
///     only a proven later episode of the member supersedes it.
/// </summary>
public sealed class ApplyAdministratorAssignmentRestorationHandler(AdministratorReceiverSupport support)
    : IRequestHandler<ApplyAdministratorAssignmentRestoration, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<ApplyAdministratorAssignmentRestoration> context, CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyAdmissionAsync(request.Source, request, request.MemberEpisodeId,
            static kind => kind is AdministratorTransitionKind.RestoreAdministratorsAssignment or
                AdministratorTransitionKind.RegisterAdministratorsAssignment, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = verified.Value!.Intent;
        var tenantId = AdministratorReceiverSupport.TenantOf(request.Target);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var stream = new TeamMember(tenantId, teamId, request.MemberId, request.CommandId).Stream;
        if (request.Target != stream || intent.AssignmentId != request.AssignmentId ||
            intent.AssignmentGeneration is not { } generation || generation == 0 ||
            intent.ExpectedAssignmentRevision != request.ExpectedAssignmentRevision)
            return AdministratorReceiverSupport.Invalid<ReceiverOutcome>("The command does not match the admitted assignment.");
        var guard = (await support.Guards.LoadAsync(tenantId, request.CommandId, request.MemberEpisodeId, request.OperationId, ct).ConfigureAwait(false)).Guard;
        var gate = AdministratorSupersession.Of(guard.GateRestoration(request.OperationId));
        var member = await support.Reader.HydrateAsync(Member.ForVerification(tenantId, request.MemberId), ct)
            .ConfigureAwait(false);
        var memberStop = AdministratorSupersession.Of(member, request.MemberEpisodeId);
        var provenance = AdministratorReceiverSupport.Provenance(request, nameof(ApplyAdministratorAssignmentRestoration),
            stream, intent, verified.Value.FactEventId);
        return await support.ApplyAsync(() => new TeamMember(tenantId, teamId, request.MemberId, request.CommandId),
            assignment => assignment.Acceptance, AcceptedOperationBinding.Of(provenance),
            _ => gate ?? memberStop,
            (TeamMember assignment) => assignment.ApplyAssignment(provenance, request.MemberEpisodeId,
                (long)request.ExpectedAssignmentRevision, (long)generation - 1), context, ct).ConfigureAwait(false);
    }
}
