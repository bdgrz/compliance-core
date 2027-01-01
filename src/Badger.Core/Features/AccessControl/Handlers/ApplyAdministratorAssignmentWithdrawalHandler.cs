using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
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
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Removes the administrators-team assignment a withdrawal admitted, at the revision and generation it pinned.</summary>
public sealed class ApplyAdministratorAssignmentWithdrawalHandler(AdministratorReceiverSupport support)
    : IRequestHandler<ApplyAdministratorAssignmentWithdrawal, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<ApplyAdministratorAssignmentWithdrawal> context, CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyAdmissionAsync(request.Source, request, request.MemberEpisode,
            static kind => kind == AdministratorTransitionKind.RemoveAdministratorsAssignment, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = verified.Value!.Intent;
        var tenantId = AdministratorReceiverSupport.TenantOf(request.Target);
        var teamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var stream = new TeamMember(tenantId, teamId, request.MemberId, request.CommandId).Stream;
        if (request.Target != stream || intent.AssignmentId != request.AssignmentId || intent.AssignmentGeneration is null)
            return AdministratorReceiverSupport.Invalid<ReceiverOutcome>("The command does not match the admitted removal.");
        var provenance = AdministratorReceiverSupport.Provenance(request, nameof(ApplyAdministratorAssignmentWithdrawal),
            stream, intent, verified.Value.FactEventId);
        var generation = (long)intent.AssignmentGeneration.Value;
        return await support.ApplyAsync(() => new TeamMember(tenantId, teamId, request.MemberId, request.CommandId),
            assignment => assignment.Acceptance, AcceptedOperationBinding.Of(provenance),
            assignment => AdministratorSupersession.Of(assignment, request.MemberEpisode),
            (TeamMember assignment) => assignment.ApplyRemoval(provenance, request.MemberEpisode, request.ExpectedRevision ?? -1,
                generation), context, ct).ConfigureAwait(false);
    }
}
