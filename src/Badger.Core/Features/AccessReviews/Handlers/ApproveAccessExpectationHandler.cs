using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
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
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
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
///     Records the acting member's personal expectation approval on its expectation line; HTTP-only, never an MCP
///     tool. The proposer may approve only under an approved waiver scoped to the exact expectation. The command id
///     is the logical operation identity, so an exact retry returns the original frozen view.
/// </summary>
public sealed class ApproveAccessExpectationHandler(NativeOperationExecutor operations,
    AccessExpectationsReader expectations, IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content,
    TimeProvider clock, RestrictedApplicationVisibility visibility)
    : IRequestHandler<ApproveAccessExpectation, AccessExpectationView>
{
    const string CommandKind = "ApproveAccessExpectation";

    public async ValueTask<Result<AccessExpectationView>> HandleAsync(
        IRequestContext<ApproveAccessExpectation> context, CancellationToken ct)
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
        IRequestContext<ApproveAccessExpectation> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.Forbidden,
                "Access review sign-off requires personal HTTP submission.");
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ExpectedRevision < 0)
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.Validation,
                "An approval requires a command id and a non-negative expected revision.");
        var actor = AccessReviewActor.From(context);
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, actor.UserId,
                request.SystemInstanceId, ct).ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.NotFound,
                "The system instance was not found.");
        var digest = AuthoredIntentDigest.Compute(request);
        var lineId = await expectations.ResolveLineAsync(request.TenantId, request.SystemInstanceId,
            request.ExpectationId, request.CommandId, CommandKind, digest, ct).ConfigureAwait(false);
        if (lineId is not { } line)
            return AccessReviewOutcome.Failure<AccessExpectationView>(RequestErrorKind.NotFound,
                "The expectation was not found.");

        var now = clock.GetUtcNow();
        var stream = new AccessExpectation(request.TenantId, line).Stream;
        var provenance = AccessReviewOperation.Provenance(request.CommandId, CommandKind, stream, actor.Reference,
            request.ExpectedRevision, digest, now);
        var binding = AcceptedOperationBinding.Of(provenance);

        FirstResponseDescriptor? response = null;
        AccessReviewPreparedCut? preparedCut = null;
        ImmutableContentRef? result = null;
        Uuid? waiverId = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<AccessExpectation>(binding,
            () => new AccessExpectation(request.TenantId, line, request.CommandId, request.ExpectationId),
            expectation => expectation.Acceptance,
            async (owner, prepareCt) =>
            {
                var folded = await AccessExpectationLine.ReadAsync(owner, events, content, request.TenantId,
                    prepareCt).ConfigureAwait(false);
                var prepared = owner.PrepareApproval(request.ExpectedRevision, request.ExpectationId);
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                SeparationOfDutiesWaiver? waiver = null;
                if (request.SeparationOfDutiesWaiverId is { } requested)
                    waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId, requested), prepareCt)
                        .ConfigureAwait(false);
                var scope = new SeparationOfDutiesWaiverScope(SeparationOfDutiesRecordTypes.AccessExpectation,
                    request.ExpectationId, request.ExpectationId, 1, SeparationOfDutiesActions.Approve);
                var conflict = owner.SelectedProposal!.ProposerMemberId == actor.MemberId;
                if (waiver is not null && (!conflict || waiver.TenantId != request.TenantId ||
                                           !waiver.Allows(scope, actor.MemberId, now)))
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Forbidden,
                        "The separation-of-duties waiver is not active for this member and expectation.");
                if (conflict && waiver is null)
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Forbidden,
                        "The member who proposed an expectation cannot approve it.");
                waiverId = waiver?.Id;
                var approved = folded.Find(request.ExpectationId)! with
                {
                    Status = AccessExpectation.Approved,
                    ApprovedBy = actor.Reference,
                    ApprovedAt = now,
                    SeparationOfDutiesWaiverId = waiverId,
                    Revision = request.ExpectedRevision + 1,
                };
                var body = await AccessReviewContent.WriteAsync(content, request.TenantId,
                    AccessReviewContent.ApprovedExpectationSchema, approved, prepareCt).ConfigureAwait(false);
                result = await AccessReviewContent.WriteResultAsync(content, request.TenantId,
                    AccessReviewContent.ApprovedExpectationSchema, body, prepareCt).ConfigureAwait(false);
                response = AccessReviewContent.OkResponse(AccessReviewContent.ApprovedExpectationSchema, body);
                preparedCut = AccessReviewPreparedCut.Capture(owner);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (AccessExpectation expectation, ImmutableContentRef frozen) =>
            {
                if (preparedCut?.Matches(expectation) != true)
                    return AccessReviewPreparedCut.Changed();
                return expectation.Approve(provenance, request.ExpectationId, actor.Reference, now,
                waiverId, frozen, result!);
            }), context, ct).ConfigureAwait(false);
        return await AccessReviewContent.ResponseAsync<AccessExpectationView>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }
}
