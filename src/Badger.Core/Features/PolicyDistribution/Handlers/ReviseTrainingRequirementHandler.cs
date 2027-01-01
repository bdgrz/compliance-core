using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.PolicyDistribution.Handlers;

/// <summary>
///     Defines an immutable successor version at the expected version, the sole logical concurrency counter. The
///     command id is the logical operation identity, so an exact retry replays the original registration even after
///     later revisions; launched campaigns keep the version they pinned.
/// </summary>
public sealed class ReviseTrainingRequirementHandler(NativeOperationExecutor operations,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ReviseTrainingRequirement, TrainingRequirementRegistration>
{
    const string CommandKind = "ReviseTrainingRequirement";

    public async ValueTask<Result<TrainingRequirementRegistration>> HandleAsync(
        IRequestContext<ReviseTrainingRequirement> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.RequirementId == Uuid.Empty || request.ExpectedVersion < 0)
            return Failure(RequestErrorKind.Validation,
                "A revision requires a command id, a requirement id and a non-negative expected version.");
        var actor = PolicyActor.From(context, request.TenantId);
        var now = clock.GetUtcNow();
        var stream = new TrainingRequirement(request.TenantId, request.RequirementId).Stream;
        var provenance = PolicyCampaignContent.Provenance(request.CommandId, CommandKind, stream, stream,
            actor.Reference, request.ExpectedVersion, AuthoredIntentDigest.Compute(request), now) with
        { FirstOwner = stream };
        var binding = AcceptedOperationBinding.Of(provenance);
        ImmutableContentRef? definition = null;
        ImmutableContentRef? result = null;
        string? definitionSha = null;

        async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(TrainingRequirement requirement,
            CancellationToken token)
        {
            if (!requirement.IsDefined || requirement.ProgramId != request.ProgramId)
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The training requirement was not found."));
            var prepared = requirement.PrepareRevise(request.ExpectedVersion);
            if (!prepared.IsSuccess)
                return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            if (TrainingRequirementRules.Validate(request.Content) is { } error)
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation, error));
            var clean = TrainingRequirementRules.Clean(request.Content);
            definitionSha = TrainingRequirementRules.Hash(clean);
            var registration = new TrainingRequirementRegistration(request.RequirementId, requirement.Identifier,
                requirement.CurrentVersion + 1);
            definition = await TrainingRequirementRules.WriteContentAsync(content, request.TenantId, clean, token)
                .ConfigureAwait(false);
            var body = await PolicyCampaignContent.WriteAsync(content, request.TenantId,
                PolicyCampaignContent.TrainingRegistrationSchema, registration, token).ConfigureAwait(false);
            result = await PolicyCampaignContent.WriteResultAsync(content, request.TenantId,
                PolicyCampaignContent.TrainingRegistrationSchema, body, token).ConfigureAwait(false);
            return Result<FirstResponseDescriptor>.Success(
                PolicyCampaignContent.OkResponse(PolicyCampaignContent.TrainingRegistrationSchema, body));
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<TrainingRequirement>(binding,
            () => new TrainingRequirement(request.TenantId, request.RequirementId, request.CommandId),
            requirement => requirement.Acceptance,
            PrepareAsync,
            (TrainingRequirement requirement, ImmutableContentRef frozen) => requirement.Revise(provenance,
                definition!, definitionSha!, actor.Reference, now, frozen, result!)),
            context, ct).ConfigureAwait(false);
        return await PolicyCampaignContent.ResponseAsync<TrainingRequirementRegistration>(content, request.TenantId,
            outcome, ct).ConfigureAwait(false);
    }

    static Result<TrainingRequirementRegistration> Failure(RequestErrorKind kind, string message) =>
        Result<TrainingRequirementRegistration>.Failure(new RequestError(kind, message));
}
