using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Work.Commands;
namespace Badger.Features.Changes.Handlers;

public sealed class LinkImpactReviewWorkHandler(SignificantChangeOperations operations,
    IChangeImpactWorkOwnershipReader ownership) : IRequestHandler<LinkImpactReviewWork, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<LinkImpactReviewWork> context, CancellationToken ct)
    {
        if (!RequestActor.IsSystem(context.Actor))
            return ValueTask.FromResult(Result<UnitResult>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Impact-review work links may only be written by a trusted reactor.")));
        var request = context.Request;
        if (request.ContentVersion <= 0)
            return ValueTask.FromResult(Result<UnitResult>.Failure(new RequestError(RequestErrorKind.Validation,
                "The exact assessment content version is required.")));
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ChangeId, request.CommandId,
            nameof(LinkImpactReviewWork), null, ActorReference.ForSystemProcess("reactor:LinkImpactReviewWork", "LinkImpactReviewWork"),
            async (snapshot, operation, token) =>
            {
                if (snapshot.View is not { CurrentAssessment: { } assessment } state ||
                    assessment.ContentVersion != request.ContentVersion)
                    return Result.Failure(NotCurrent(snapshot.View, request.ContentVersion));
                var ids = assessment.RelatedReviewWorkIds.Concat(assessment.RelatedCorrectiveActionIds)
                    .OrderBy(static id => id.ToString(), StringComparer.Ordinal).ToArray();
                var ready = await ownership.ConfirmOwnedByProgramAsync(request.TenantId, request.ProgramId, ids, token).ConfigureAwait(false);
                return !ready.IsSuccess ? ready : SignificantChangeOperations.Outcome(snapshot.Rules.LinkReviewWork(
                    state.Revision, ids, assessment.AssessedByMemberId, assessment.AssessedByDisplay, operation.AcceptedAt));
            }, ct);
    }

    /// <summary>
    ///     Separates an assessment that a newer content version has replaced (terminal) or that the owner does not show
    ///     yet (transient) from a request that never matched this change.
    /// </summary>
    static RequestError NotCurrent(SignificantChangeView? current, int contentVersion)
    {
        if (current is null)
            return new RequestError(RequestErrorKind.Conflict,
                "The requested significant-change assessment is no longer current.");
        if (contentVersion > current.CurrentVersionNumber)
            return ImpactReactionOutcomes.NotReady("The requested significant-change assessment is not visible yet.");
        return current.Assessments.Any(item => item.ContentVersion == contentVersion) &&
               contentVersion < current.CurrentVersionNumber
            ? ImpactReactionOutcomes.Superseded
            : new RequestError(RequestErrorKind.Conflict,
                "The requested significant-change assessment is no longer current.");
    }
}
