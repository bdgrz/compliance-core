using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.Providers.Handlers;

/// <summary>
///     The report pair of the generic acquire receiver: it holds the exact report revision a review pinned at
///     admission. A report that was revised since rejects the review, and the abort path cancels it and fences the
///     key so a delayed acquisition cannot recreate the hold.
/// </summary>
sealed class AuthorizeProviderAssuranceReportProviderReviewUseHandler(IAggregateReader reader,
    IAggregateExecutor executor, IImmutableContentStore content, TimeProvider clock, ProviderReviewVerifier verifier)
    : AuthorizeSourceUseHandler<ProviderAssuranceReport, AuthorizeProviderAssuranceReportProviderReviewUse>(reader,
        executor, content, clock)
{
    protected override ProviderAssuranceReport Open(AuthorizeProviderAssuranceReportProviderReviewUse request,
        Uuid selectedCommandId) =>
        new(ProviderReviewEffects.TenantOf(request.Target), request.ProviderId, request.SourceOwnerId,
            selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(
        AuthorizeProviderAssuranceReportProviderReviewUse request, CancellationToken ct) =>
        verifier.AuthorizeSourceAsync(request, ct);

    protected override ValueTask<Result> VerifyPinnedAsync(ProviderAssuranceReport owner,
        SourceUseRequirement requirement, CancellationToken ct)
    {
        if (!owner.Exists)
            return ValueTask.FromResult(Result.Failure(ProviderReviewEffects.Transient(
                "The assurance report is not visible yet.")));
        return ValueTask.FromResult(IsPinned(owner, requirement)
            ? Result.Success
            : Result.Failure(ProviderReviewEffects.Permanent(
                "The assurance report was revised after the review was admitted.")));
    }

    protected override bool IsPinned(ProviderAssuranceReport owner, SourceUseRequirement requirement) =>
        owner.LatestFact is { } latest && latest.Metadata.EventId == requirement.ContentEvent.EventId &&
        (ulong)owner.Revision == requirement.ResourceRevision;

    protected override Func<ProviderAssuranceReport, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (ProviderAssuranceReport report, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            report.AuthorizeProviderReviewUse(provenance, intent, generation);

    protected override ValueTask<Result<ReceiverOutcome>> RefuseAsync(
        AuthorizeProviderAssuranceReportProviderReviewUse request, SourceUseSource source, string reason,
        IExecutionContext context, CancellationToken ct) => ValueTask.FromResult(
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null)));
}
