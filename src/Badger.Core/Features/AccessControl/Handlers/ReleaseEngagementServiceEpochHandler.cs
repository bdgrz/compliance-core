using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The service epoch pair of the generic settle receiver. The terminal fact is resolved from the engagement owner;
///     a settlement before any grant fences the key so a delayed acquisition is refused. Permanent practice
///     commitments are never touched.
/// </summary>
sealed class ReleaseEngagementServiceEpochHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier)
    : EngagementUseSettleHandler<ClientServiceIndependence, ReleaseEngagementServiceEpoch>(reader, executor, content,
        clock, verifier)
{
    protected override string CommandKind => nameof(ReleaseEngagementServiceEpoch);

    protected override ClientServiceIndependence Open(ReleaseEngagementServiceEpoch request, Uuid selectedCommandId) =>
        new(EngagementPersonalDecisionVerifier.TenantOf(request.Target), selectedCommandId);

    protected override Func<ClientServiceIndependence, OperationProvenance, ImmutableContentRef, long, Result> SettleOperation() =>
        (ClientServiceIndependence owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.SettleEngagementEpoch(provenance, intent, generation);
}
