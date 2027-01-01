using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Commands;
namespace Badger.Features.PolicyDistribution.Handlers;

/// <summary>
///     Admits a reviewed completion on the campaign at the expected campaign revision; the participant applies it
///     afterwards.
/// </summary>
sealed class RecordTrainingCompletionHandler(CampaignSource campaigns, TimeProvider clock,
    PolicyParticipantAdmission admission) : IRequestHandler<RecordTrainingCompletion, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<RecordTrainingCompletion> context, CancellationToken ct) =>
        PolicyCampaignFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<OperationAcceptedResponse>> HandleCoreAsync(
        IRequestContext<RecordTrainingCompletion> context, CancellationToken ct)
    {
        var request = context.Request;
        var source = await campaigns.ReadOwnerAsync(request.TenantId, request.ProgramId, request.CampaignId,
            request.CommandId, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result<OperationAcceptedResponse>.Failure(source.Error);
        var actor = PolicyActor.From(context, request.TenantId);
        var now = clock.GetUtcNow();
        var plan = new ParticipantAdmissionPlan(request.CommandId, request.PersonId, request.ExpectedCampaignRevision,
            nameof(RecordTrainingCompletion), AdmittedChildKind.TrainingCompletion,
            PolicyCampaignContent.CompletionCommandSchema, actor.Reference, null, false, now);
        return await admission.AdmitAsync(context, request.TenantId, request.ProgramId, request.CampaignId, plan, request,
            current => ValueTask.FromResult(CampaignRules.CheckCompletion(current, request, now)), ct)
            .ConfigureAwait(false);
    }
}
