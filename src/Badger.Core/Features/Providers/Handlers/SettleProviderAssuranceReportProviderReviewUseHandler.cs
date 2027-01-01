using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.Providers.Handlers;

/// <summary>
///     The report pair of the generic settle receiver. The terminal fact is resolved from the review owner: a
///     recording requires <c>irreversible_decision</c>, a cancellation requires <c>canceled</c>. A settlement before
///     any grant fences the key; a missing terminal fact is a transient wait, never an inferred cancellation.
/// </summary>
sealed class SettleProviderAssuranceReportProviderReviewUseHandler(IAggregateReader reader,
    IAggregateExecutor executor, IImmutableContentStore content, TimeProvider clock, ProviderReviewVerifier verifier)
    : SettleSourceUseHandler<ProviderAssuranceReport, SettleProviderAssuranceReportProviderReviewUse>(reader, executor,
        content, clock)
{
    protected override ProviderAssuranceReport Open(SettleProviderAssuranceReportProviderReviewUse request,
        Uuid selectedCommandId) =>
        new(ProviderReviewEffects.TenantOf(request.Target), request.ProviderId, request.SourceOwnerId,
            selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(
        SettleProviderAssuranceReportProviderReviewUse request, CancellationToken ct) =>
        verifier.SettleSourceAsync(request, ct);

    protected override Func<ProviderAssuranceReport, OperationProvenance, ImmutableContentRef, long, Result> SettleOperation() =>
        (ProviderAssuranceReport report, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            report.SettleProviderReviewUse(provenance, intent, generation);
}
