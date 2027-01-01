using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Criteria.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Criteria.Aggregates;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Events;
using Badger.Features.Criteria.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Criteria.History;

/// <summary>Verified licensed source history outside the bounded overlay command owner; public output still uses its usage policy.</summary>
public static class CriteriaTextOverlayHistory
{
    /// <summary>Composes the exact supplied revisions at the hydrated owner's immutable source cut.</summary>
    public static async Task<IReadOnlyList<CriteriaTextOverlayRevision>> ReadAsync(IAggregateReader reader,
        IDomainEventReader events, IImmutableContentStore content, Uuid tenant, Uuid edition, string identifier,
        CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new CriteriaTextOverlay(tenant, edition, identifier), ct).ConfigureAwait(false);
        var facts = await NativeOwnerHistory.ReadAsync<CriteriaTextOverlayEntryRevised>(events, owner, ct).ConfigureAwait(false);
        if (facts.Count != owner.Revision || facts.Count > 0 &&
            (owner.Latest is not { } latest || ContentDigest.OfJson(facts[^1]) != ContentDigest.OfJson(latest)))
            throw new ImmutableContentIntegrityException("The supplied overlay history differs from its hydrated native cut.");
        var revisions = new List<CriteriaTextOverlayRevision>(facts.Count);
        foreach (var fact in facts)
        {
            if (fact.TenantId != tenant || fact.EditionId != edition || fact.Identifier != identifier ||
                fact.Revision != revisions.Count + 1)
                throw new ImmutableContentIntegrityException("The supplied overlay source has another criterion or revision.");
            revisions.Add(await ReadRevisionAsync(content, fact, ct).ConfigureAwait(false));
        }
        return revisions;
    }

    /// <summary>Verifies one original licensed source body without changing its text, flags, attribution or accepted time.</summary>
    public static async Task<CriteriaTextOverlayRevision> ReadRevisionAsync(IImmutableContentStore content,
        CriteriaTextOverlayEntryRevised fact, CancellationToken ct = default)
    {
        var owner = new CriteriaTextOverlay(fact.TenantId, fact.EditionId, fact.Identifier);
        if (fact.OverlayContent.Schema != CriteriaTextOverlay.ContentSchema ||
            fact.OverlayContent.MediaType != ImmutableContentStoreExtensions.JsonMediaType ||
            fact.Revision < 1 || fact.FirstResponse is null || fact.OperationResult is null ||
            !NativeOwnerHistory.IsOwnRoot(owner, fact.Operation, nameof(SetCriteriaTextOverlay), (ulong)(fact.Revision - 1)))
            throw new ImmutableContentIntegrityException("The supplied overlay has another native root or revision.");
        var supplied = await content.ReadJsonAsync<CriteriaTextOverlayContent>(fact.TenantId.ToString(), fact.OverlayContent, ct)
            .ConfigureAwait(false);
        if (CriteriaTextOverlayRules.Clean(supplied) is not { } clean || clean != supplied ||
            fact.Operation.Actor.Kind != "member")
            throw new ImmutableContentIntegrityException("The supplied overlay content does not satisfy its original contract.");
        return new CriteriaTextOverlayRevision(fact.TenantId, fact.EditionId, fact.Identifier, fact.Revision,
            supplied, fact.Operation.Actor, fact.Operation.AcceptedAt);
    }
}
