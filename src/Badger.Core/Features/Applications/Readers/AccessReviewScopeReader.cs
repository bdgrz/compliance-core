using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Applications.Readers;

/// <summary>Verified source history and effective-date composition outside compact scope authority.</summary>
public static class AccessReviewScopeReader
{
    public const string DecisionSchema = "system-instance-access-review-scope-decision.v2";

    public static async Task<IReadOnlyList<AccessReviewScopeDecisionView>> ReadAsync(IAggregateReader reader,
        IDomainEventReader events, IImmutableContentStore content, Uuid tenant, Uuid application, Uuid instance,
        CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new SystemInstanceAccessReviewScope(tenant, instance), ct).ConfigureAwait(false);
        var facts = await NativeOwnerHistory.ReadAsync<AccessReviewScopeDecided>(events, owner, ct).ConfigureAwait(false);
        if (facts.Count != owner.Revision || facts.Count > 0 &&
            (owner.Latest is not { } latest || ContentDigest.OfJson(facts[^1]) != ContentDigest.OfJson(latest)))
            throw new ImmutableContentIntegrityException("The scope history differs from its hydrated exact source cut.");
        var decisions = new List<AccessReviewScopeDecisionView>(facts.Count);
        foreach (var fact in facts)
        {
            if (fact.TenantId != tenant || fact.ApplicationId != application || fact.SystemInstanceId != instance ||
                fact.Sequence != decisions.Count + 1 || decisions.Count > 0 && fact.EffectiveFrom < decisions[^1].EffectiveFrom)
                throw new ImmutableContentIntegrityException("The scope source has another parent, instance or effective-date sequence.");
            decisions.Add(await ReadDecisionAsync(content, fact, ct).ConfigureAwait(false));
        }
        return decisions;
    }

    public static async Task<AccessReviewScopeDecisionView> ReadDecisionAsync(IImmutableContentStore content,
        AccessReviewScopeDecided fact, CancellationToken ct = default)
    {
        var owner = new SystemInstanceAccessReviewScope(fact.TenantId, fact.SystemInstanceId);
        if (fact.Content is null || fact.Operation is null || fact.Operation.Actor is null || fact.Content.Schema != DecisionSchema || fact.Sequence < 1 || fact.SystemInstanceRevision < 1 ||
            fact.DecisionId != fact.Operation.LogicalId || fact.FirstResponse is null || fact.OperationResult is null ||
            !NativeOwnerHistory.IsOwnRoot(owner, fact.Operation, nameof(DecideAccessReviewScope), (ulong)(fact.Sequence - 1)))
            throw new ImmutableContentIntegrityException("The scope decision has another exact native root.");
        var decision = await content.ReadJsonAsync<AccessReviewScopeDecisionView>(fact.TenantId.ToString(), fact.Content, ct)
            .ConfigureAwait(false);
        if (decision.ApprovedBy is null || decision.ApprovedBy.Kind != "member" ||
            !Uuid.TryParse(decision.ApprovedBy.Id, null, out var memberId) || memberId == Uuid.Empty ||
            decision.TenantId != fact.TenantId || decision.ApplicationId != fact.ApplicationId ||
            decision.SystemInstanceId != fact.SystemInstanceId || decision.SystemInstanceRevision != fact.SystemInstanceRevision ||
            decision.DecisionId != fact.DecisionId || decision.Sequence != fact.Sequence ||
            decision.EffectiveFrom != fact.EffectiveFrom || decision.ApprovedBy != fact.Operation.Actor ||
            decision.DecidedAt != fact.Operation.AcceptedAt || decision.Decision is not ("included" or "excluded") ||
            string.IsNullOrWhiteSpace(decision.Reason) || decision.Reason != decision.Reason.Trim() || decision.Reason.Length > 2000 ||
            decision.ReviewBy is { } review && review <= decision.EffectiveFrom)
            throw new ImmutableContentIntegrityException("The scope body differs from its exact source decision and content rules.");
        return decision;
    }

    public static AccessReviewScopeView View(Uuid tenant, Uuid application, Uuid instance,
        IReadOnlyList<AccessReviewScopeDecisionView> decisions, DateTimeOffset asOf)
    {
        var effective = AccessReviewScopeStatus.EffectiveAt(decisions, asOf);
        return new AccessReviewScopeView(tenant, application, instance, asOf,
            effective?.Decision ?? AccessReviewScopeStatus.Unresolved, effective, decisions);
    }
}
