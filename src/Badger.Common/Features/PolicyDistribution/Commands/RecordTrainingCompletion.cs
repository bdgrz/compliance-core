using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>
///     Records a reviewed manual or LMS-export completion for one person. The campaign admits the complete result
///     first (<paramref name="ExpectedCampaignRevision" /> is the campaign's logical revision).
/// </summary>
[Discriminator("bdgrz.training_completion.record", 2)]
public sealed record RecordTrainingCompletion(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid CampaignId,
    Uuid PersonId, long RequirementVersion, DateOnly CompletedOn, string Source, string EvidenceReference,
    long ExpectedCampaignRevision)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
