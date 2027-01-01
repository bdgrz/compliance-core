using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Records the acting member's personal approval of a missing-population exception as its own owner; HTTP-only.
///     The exception id is the logical operation identity and the owner identity, so an exact retry returns the
///     original frozen exception and unrelated exceptions never contend.
/// </summary>
public sealed class ExemptMissingAccessPopulationHandler(NativeOperationExecutor operations,
    IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content, TimeProvider clock,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<ExemptMissingAccessPopulation, AccessPopulationExceptionView>
{
    const string CommandKind = "ExemptMissingAccessPopulation";

    public async ValueTask<Result<AccessPopulationExceptionView>> HandleAsync(
        IRequestContext<ExemptMissingAccessPopulation> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return AccessReviewOutcome.Failure<AccessPopulationExceptionView>(RequestErrorKind.Forbidden,
                "Access review sign-off requires personal HTTP submission.");
        var request = context.Request;
        if (request.ExceptionId == Uuid.Empty || request.ExpectedRevision < 0)
            return AccessReviewOutcome.Failure<AccessPopulationExceptionView>(RequestErrorKind.Validation,
                "A population exception requires its immutable exception id and a non-negative expected revision.");
        var instance = await ScopedSystemInstanceSource.FindAsync(reader, events, request.TenantId,
            request.ApplicationId, request.SystemInstanceId, ct).ConfigureAwait(false);
        if (instance is null)
            return AccessReviewOutcome.Failure<AccessPopulationExceptionView>(
                RequestErrorKind.NotFound, "The system instance was not found.");
        var actor = AccessReviewActor.From(context);
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, actor.UserId,
                instance.ApplicationId, instance.Id, ct).ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessPopulationExceptionView>(
                RequestErrorKind.NotFound, "The system instance was not found.");

        var now = clock.GetUtcNow();
        var stream = new AccessPopulationException(request.TenantId, request.ExceptionId).Stream;
        var provenance = AccessReviewOperation.Provenance(request.ExceptionId, CommandKind, stream, actor.Reference,
            request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);
        var current = await reader.HydrateAsync(new AccessPopulationException(request.TenantId,
            request.ExceptionId, request.ExceptionId), ct).ConfigureAwait(false);

        FirstResponseDescriptor? response = null;
        ImmutableContentRef? exceptionContent = null;
        ImmutableContentRef? result = null;
        if (current.Acceptance.Decide(binding) == NativeAcceptanceDecision.None)
        {
            var prepared = current.PrepareRecord(request.ExpectedRevision);
            if (!prepared.IsSuccess)
                return Result<AccessPopulationExceptionView>.Failure(prepared.Error!);
            if (!AccessReviewVocabulary.IsBoundedText(request.Reason, 4000))
                return AccessReviewOutcome.Failure<AccessPopulationExceptionView>(RequestErrorKind.Validation,
                    "A population exception requires a reason of at most 4000 characters.");
            if (request.ExpiresAt <= now)
                return AccessReviewOutcome.Failure<AccessPopulationExceptionView>(RequestErrorKind.Validation,
                    "A population exception must expire in the future.");
            var view = new AccessPopulationExceptionView(request.ExceptionId, instance.Id, request.Reason.Trim(),
                request.ExpiresAt, actor.Reference, now);
            exceptionContent = await AccessReviewContent.WriteAsync(content, request.TenantId,
                AccessReviewContent.PopulationExceptionSchema, view, ct).ConfigureAwait(false);
            result = await AccessReviewContent.WriteResultAsync(content, request.TenantId,
                AccessReviewContent.PopulationExceptionSchema, exceptionContent, ct).ConfigureAwait(false);
            response = AccessReviewContent.OkResponse(AccessReviewContent.PopulationExceptionSchema,
                exceptionContent);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<AccessPopulationException>(binding,
            () => new AccessPopulationException(request.TenantId, request.ExceptionId, request.ExceptionId),
            exception => exception.Acceptance,
            exception => AccessReviewOperation.Prepare(exception.PrepareRecord(request.ExpectedRevision), response,
                "The population exception changed while it was prepared; reload and retry."),
            (AccessPopulationException exception, ImmutableContentRef frozen) => exception.Record(provenance, request.SystemInstanceId, exceptionContent!, frozen,
                result!)), context, ct).ConfigureAwait(false);
        return await AccessReviewContent.ResponseAsync<AccessPopulationExceptionView>(content, request.TenantId,
            outcome, ct).ConfigureAwait(false);
    }
}
