using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.PolicyDistribution.Commands;

/// <summary>
///     Defines an immutable successor version; launched campaigns keep their version.
///     <paramref name="ExpectedVersion" /> is the sole logical concurrency counter.
/// </summary>
[Discriminator("bdgrz.training_requirement.revise", 2)]
public sealed record ReviseTrainingRequirement(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid RequirementId, long ExpectedVersion, TrainingRequirementContent Content)
    : IRequest<TrainingRequirementRegistration>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
