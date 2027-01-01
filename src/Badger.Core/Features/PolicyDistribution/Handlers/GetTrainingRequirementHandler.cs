using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Rules;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.PolicyDistribution.Handlers;

public sealed class GetTrainingRequirementHandler(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
    : IRequestHandler<GetTrainingRequirement, TrainingRequirementView>
{
    public async ValueTask<Result<TrainingRequirementView>> HandleAsync(
        IRequestContext<GetTrainingRequirement> context, CancellationToken ct)
    {
        var request = context.Request;
        var requirement = await reader.HydrateAsync(new TrainingRequirement(request.TenantId,
            request.RequirementId), ct).ConfigureAwait(false);
        if (!requirement.IsDefined || requirement.ProgramId != request.ProgramId)
            return Result<TrainingRequirementView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The training requirement was not found."));
        try
        {
            return await TrainingRequirementRules.ViewAsync(content, events, requirement, request.Version, ct)
                    .ConfigureAwait(false) is { } view
                ? Result<TrainingRequirementView>.Success(view)
                : Result<TrainingRequirementView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The training requirement was not found."));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<TrainingRequirementView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The training requirement content cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
