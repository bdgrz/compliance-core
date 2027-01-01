using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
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
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Reinstates the member episode a restoration admitted. It waits behind any earlier unfinished withdrawal of
///     the same episode and reason, and a later withdrawal supersedes it.
/// </summary>
public sealed class ApplyMemberRestorationHandler(AdministratorReceiverSupport support)
    : IRequestHandler<ApplyMemberRestoration, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ApplyMemberRestoration> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyAdmissionAsync(request.Source, request, request.MemberEpisode,
            static kind => kind == AdministratorTransitionKind.ReinstateMember, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = verified.Value!.Intent;
        var tenantId = AdministratorReceiverSupport.TenantOf(request.Target);
        var stream = Member.ForOperation(tenantId, request.MemberId, request.CommandId).Stream;
        if (request.Target != stream)
            return AdministratorReceiverSupport.Invalid<ReceiverOutcome>("The command does not match the admitted restoration.");
        var guard = (await support.Guards.LoadAsync(tenantId, request.CommandId, request.MemberEpisode, request.OperationId, ct).ConfigureAwait(false)).Guard;
        var gate = guard.GateRestoration(request.OperationId);
        var provenance = AdministratorReceiverSupport.Provenance(request, nameof(ApplyMemberRestoration), stream, intent,
            verified.Value.FactEventId);
        var actorMemberId = AdministratorReceiverSupport.ActorMemberId(intent);
        var actorDisplay = intent.Header.OriginalActor.Display;
        return await support.ApplyAsync(() => Member.ForOperation(tenantId, request.MemberId, request.CommandId),
            member => member.Acceptance, AcceptedOperationBinding.Of(provenance),
            member => AdministratorSupersession.Of(gate) ?? AdministratorSupersession.Of(member, request.MemberEpisode),
            (Member member) => member.Reinstate(provenance, request.Intent, null, actorMemberId, actorDisplay,
                intent.Header.AcceptedAt, request.MemberEpisode, -1), context, ct).ConfigureAwait(false);
    }
}
