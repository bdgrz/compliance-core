using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Proposes an expectation on its expectation line. A root expectation opens a new line (expected revision zero);
///     a successor joins the line of its approved predecessor, so a predecessor and its successors share one conflict
///     key and two successors racing one predecessor serialize on the line revision. The expectation id is the
///     logical operation identity, so an exact retry returns the original frozen view even after later changes.
/// </summary>
public sealed class ProposeAccessExpectationHandler(NativeOperationExecutor operations,
    AccessExpectationsReader expectations, IAggregateReader reader, IDomainEventReader events,
    IImmutableContentStore content, TimeProvider clock, RestrictedApplicationVisibility visibility)
    : IRequestHandler<ProposeAccessExpectation, AccessExpectationView>
{
    const string CommandKind = "ProposeAccessExpectation";

    public async ValueTask<Result<AccessExpectationView>> HandleAsync(
        IRequestContext<ProposeAccessExpectation> context, CancellationToken ct)
    {
        try
        {
            return await HandleCoreAsync(context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<AccessExpectationView>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact scoped expectation source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<AccessExpectationView>> HandleCoreAsync(
        IRequestContext<ProposeAccessExpectation> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.ExpectationId == Uuid.Empty || request.ExpectedRevision < 0)
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.Validation,
                "An expectation requires its immutable expectation id and a non-negative expected revision.");
        var instance = await ScopedSystemInstanceSource.FindAsync(reader, events, request.TenantId,
            request.ApplicationId, request.SystemInstanceId, ct).ConfigureAwait(false);
        if (instance is null)
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.NotFound,
                "The system instance was not found.");
        var actor = AccessReviewActor.From(context);
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, actor.UserId,
                instance.ApplicationId, instance.Id, ct).ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.NotFound,
                "The system instance was not found.");

        var digest = AuthoredIntentDigest.Compute(request);
        var lineId = await expectations.ResolveLineAsync(request.TenantId, request.SystemInstanceId,
            request.ExpectationId, request.ExpectationId, CommandKind, digest, ct).ConfigureAwait(false);
        if (lineId is null && request.SupersedesExpectationId is { } predecessorId)
            lineId = await expectations.ResolveLineAsync(request.TenantId, request.SystemInstanceId, predecessorId,
                ct: ct).ConfigureAwait(false) ?? Uuid.Empty;
        if (lineId == Uuid.Empty)
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.NotFound,
                "The superseded expectation was not found or is not approved.");
        var line = lineId ?? request.ExpectationId;

        var now = clock.GetUtcNow();
        var stream = new AccessExpectation(request.TenantId, line).Stream;
        var provenance = AccessReviewOperation.Provenance(request.ExpectationId, CommandKind, stream,
            actor.Reference, request.ExpectedRevision, digest, now);
        var binding = AcceptedOperationBinding.Of(provenance);

        FirstResponseDescriptor? response = null;
        AccessReviewPreparedCut? preparedCut = null;
        ImmutableContentRef? expectationContent = null;
        ImmutableContentRef? result = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<AccessExpectation>(binding,
            () => new AccessExpectation(request.TenantId, line, request.ExpectationId),
            expectation => expectation.Acceptance,
            async (owner, prepareCt) =>
            {
                var folded = await AccessExpectationLine.ReadAsync(owner, events, content, request.TenantId,
                    prepareCt).ConfigureAwait(false);
                var prepared = owner.PrepareProposal(request.ExpectedRevision, request.SystemInstanceId,
                    request.ExpectationId);
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                if (AccessExpectationRules.ValidateRule(request.RuleKind, request.Parameters) is { } invalid)
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Validation, invalid);
                if (!AccessReviewVocabulary.IsBoundedText(request.Rationale, 4000))
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Validation,
                        "An expectation requires a rationale of at most 4000 characters.");
                if (request.EffectiveUntil is { } until && until <= request.EffectiveFrom)
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Validation,
                        "An expectation must end after it takes effect.");
                if (request.SupersedesExpectationId is { } supersedes &&
                    folded.Find(supersedes) is not { Status: AccessExpectation.Approved })
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.NotFound,
                        "The superseded expectation was not found or is not approved.");
                var view = new AccessExpectationView(request.ExpectationId, instance.Id, request.SupersedesExpectationId,
                    request.RuleKind, AccessExpectationRules.Normalize(request.Parameters), request.Rationale.Trim(),
                    request.EffectiveFrom, request.EffectiveUntil, AccessExpectation.Proposed, actor.Reference, now,
                    null, null, null, request.ExpectedRevision + 1);
                expectationContent = await AccessReviewContent.WriteAsync(content, request.TenantId,
                    AccessReviewContent.ExpectationSchema, view, prepareCt).ConfigureAwait(false);
                result = await AccessReviewContent.WriteResultAsync(content, request.TenantId,
                    AccessReviewContent.ExpectationSchema, expectationContent, prepareCt).ConfigureAwait(false);
                response = AccessReviewContent.OkResponse(AccessReviewContent.ExpectationSchema, expectationContent);
                preparedCut = AccessReviewPreparedCut.Capture(owner);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (AccessExpectation expectation, ImmutableContentRef frozen) =>
            {
                if (preparedCut?.Matches(expectation) != true)
                    return AccessReviewPreparedCut.Changed();
                return expectation.Propose(provenance, request.SystemInstanceId, actor.MemberId,
                expectationContent!, frozen, result!);
            }), context, ct).ConfigureAwait(false);
        return await AccessReviewContent.ResponseAsync<AccessExpectationView>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }
}
