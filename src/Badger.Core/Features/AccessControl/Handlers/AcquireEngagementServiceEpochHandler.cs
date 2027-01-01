using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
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
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The service epoch pair of the generic acquire receiver: it holds the exact complete service history and epoch
///     an acceptance or staff assignment pinned at admission until the operation reaches a terminal fact. A service
///     recorded after admission rejects the operation and fences the key through the abort path.
/// </summary>
sealed class AcquireEngagementServiceEpochHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier)
    : EngagementUseAuthorizeHandler<ClientServiceIndependence, AcquireEngagementServiceEpoch>(reader, executor, content,
        clock, verifier)
{
    protected override string CommandKind => nameof(AcquireEngagementServiceEpoch);

    protected override ClientServiceIndependence Open(AcquireEngagementServiceEpoch request, Uuid selectedCommandId) =>
        new(EngagementPersonalDecisionVerifier.TenantOf(request.Target), selectedCommandId);

    protected override ValueTask<Result> VerifyPinnedAsync(ClientServiceIndependence owner,
        SourceUseRequirement requirement, CancellationToken ct) =>
        ValueTask.FromResult(IsPinned(owner, requirement)
            ? Result.Success
            : Stale("The service epoch advanced after the operation was admitted."));

    protected override bool IsPinned(ClientServiceIndependence owner, SourceUseRequirement requirement) =>
        owner.Epoch == requirement.ResourceRevision &&
        (owner.LatestService?.Metadata.EventId ?? Uuid.Empty) == requirement.ContentEvent.EventId;

    protected override Func<ClientServiceIndependence, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (ClientServiceIndependence owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeEngagementEpoch(provenance, intent, generation);
}
