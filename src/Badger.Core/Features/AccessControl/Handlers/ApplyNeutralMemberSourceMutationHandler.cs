using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Handlers;


/// <summary>
///     Applies the original suspend, deprovision or reinstate of a member episode the guard admitted as neutral, with
///     the authored revision. It never registers or releases availability.
/// </summary>
public sealed class ApplyNeutralMemberSourceMutationHandler(AdministratorReceiverSupport support)
    : IRequestHandler<ApplyNeutralMemberSourceMutation, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<ApplyNeutralMemberSourceMutation> context, CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyAdmissionAsync(request.Source, request, request.MemberEpisode,
            static kind => kind == AdministratorTransitionKind.NeutralMemberMutation, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = verified.Value!.Intent;
        var admitted = (TenantManagerSourceMutationAdmitted)verified.Value.Fact;
        var tenantId = AdministratorReceiverSupport.TenantOf(request.Target);
        var stream = Member.ForOperation(tenantId, request.MemberId, request.CommandId).Stream;
        var expectedKind = admitted.Operation.CommandKind switch
        {
            AdministratorCommandKinds.Suspend => "suspend",
            AdministratorCommandKinds.Deprovision => "deprovision",
            AdministratorCommandKinds.Reinstate => "reinstate",
            _ => string.Empty,
        };
        if (request.Target != stream || request.MutationKind != expectedKind)
            return AdministratorReceiverSupport.Invalid<ReceiverOutcome>("The command does not match the admitted mutation.");
        var provenance = AdministratorReceiverSupport.Provenance(request, nameof(ApplyNeutralMemberSourceMutation),
            stream, intent, verified.Value.FactEventId);
        var actorMemberId = AdministratorReceiverSupport.ActorMemberId(intent);
        var actorDisplay = intent.Header.OriginalActor.Display;
        var expected = request.ExpectedRevision ?? -1;
        var result = await AdministratorTransitionEffects.UnitResultAsync(support.Content, request.Target.Realm,
            request.OperationId, ct).ConfigureAwait(false);
        return await support.ApplyAsync(() => Member.ForOperation(tenantId, request.MemberId, request.CommandId),
            member => member.Acceptance, AcceptedOperationBinding.Of(provenance),
            member => AdministratorSupersession.Of(member, request.MemberEpisode),
            (Member member) => request.MutationKind switch
            {
                "suspend" => member.Suspend(provenance, request.Intent, result, actorMemberId, actorDisplay,
                    intent.Header.AcceptedAt, intent.Reason ?? string.Empty, request.MemberEpisode, expected),
                "deprovision" => member.Deprovision(provenance, request.Intent, result, actorMemberId, actorDisplay,
                    intent.Header.AcceptedAt, intent.Reason ?? string.Empty, request.MemberEpisode, expected),
                _ => member.Reinstate(provenance, request.Intent, result, actorMemberId, actorDisplay,
                    intent.Header.AcceptedAt, request.MemberEpisode, expected),
            }, context, ct).ConfigureAwait(false);
    }
}
