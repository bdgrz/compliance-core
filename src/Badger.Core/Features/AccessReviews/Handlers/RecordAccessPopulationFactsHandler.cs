using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Replaces a draft population's complete fact set, staged as one immutable content record. The command id is the
///     logical operation identity, so an exact retry returns the original registration even after later changes.
/// </summary>
public sealed class RecordAccessPopulationFactsHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IImmutableContentStore content, TimeProvider clock, RestrictedApplicationVisibility visibility)
    : IRequestHandler<RecordAccessPopulationFacts, AccessPopulationRegistration>
{
    const string CommandKind = "RecordAccessPopulationFacts";

    public async ValueTask<Result<AccessPopulationRegistration>> HandleAsync(
        IRequestContext<RecordAccessPopulationFacts> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ExpectedRevision < 0)
            return AccessReviewOutcome.Failure<AccessPopulationRegistration>(RequestErrorKind.Validation,
                "A facts replacement requires a command id and a non-negative expected revision.");
        var actor = AccessReviewActor.From(context);
        if (!await RestrictedAccessReviewVisibility.CanReadPopulationAsync(reader, visibility,
                request.TenantId, actor.UserId, request.PopulationId, ct).ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessPopulationRegistration>(
                RequestErrorKind.NotFound, "The population was not found.");
        if (request.Principals is null || request.Entitlements is null || request.GroupMembers is null ||
            request.Assignments is null)
            return AccessReviewOutcome.Failure<AccessPopulationRegistration>(RequestErrorKind.Validation,
                "Every fact list is required; send an empty list when the source has none.");

        var now = clock.GetUtcNow();
        var stream = new AccessPopulation(request.TenantId, request.PopulationId).Stream;
        var provenance = AccessReviewOperation.Provenance(request.CommandId, CommandKind, stream, actor.Reference,
            request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);
        var current = await reader.HydrateAsync(new AccessPopulation(request.TenantId, request.PopulationId,
            request.CommandId), ct).ConfigureAwait(false);

        FirstResponseDescriptor? response = null;
        ImmutableContentRef? facts = null;
        ImmutableContentRef? result = null;
        if (current.Acceptance.Decide(binding) == NativeAcceptanceDecision.None)
        {
            var prepared = current.PrepareRecord(request.ExpectedRevision);
            if (!prepared.IsSuccess)
                return Result<AccessPopulationRegistration>.Failure(prepared.Error!);
            facts = await AccessReviewContent.WriteAsync(content, request.TenantId, AccessReviewContent.FactsSchema,
                new AccessPopulationFacts(request.Principals, request.Entitlements, request.GroupMembers,
                    request.Assignments), ct).ConfigureAwait(false);
            var body = await AccessReviewContent.WriteAsync(content, request.TenantId,
                AccessReviewContent.RegistrationSchema,
                new AccessPopulationRegistration(request.PopulationId, request.ExpectedRevision + 1), ct)
                .ConfigureAwait(false);
            result = await AccessReviewContent.WriteResultAsync(content, request.TenantId,
                AccessReviewContent.RegistrationSchema, body, ct).ConfigureAwait(false);
            response = AccessReviewContent.OkResponse(AccessReviewContent.RegistrationSchema, body);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<AccessPopulation>(binding,
            () => new AccessPopulation(request.TenantId, request.PopulationId, request.CommandId),
            population => population.Acceptance,
            population => AccessReviewOperation.Prepare(population.PrepareRecord(request.ExpectedRevision), response,
                "The population changed while the facts were prepared; reload and retry."),
            (AccessPopulation population, ImmutableContentRef frozen) => population.Record(provenance, facts!, actor.Reference, now, frozen, result!)),
            context, ct).ConfigureAwait(false);
        return await AccessReviewContent.ResponseAsync<AccessPopulationRegistration>(content, request.TenantId,
            outcome, ct).ConfigureAwait(false);
    }
}
