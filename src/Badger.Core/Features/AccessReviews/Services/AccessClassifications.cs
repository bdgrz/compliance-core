using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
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
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Services;

/// <summary>Reads the decision history of accepted principals from their own owner streams and content.</summary>
static class AccessClassifications
{
    /// <summary>Every decision of one hydrated principal in order.</summary>
    public static async Task<IReadOnlyList<AccessPrincipalClassificationView>> HistoryAsync(
        AccessPrincipalClassification owner, IDomainEventReader events, IImmutableContentStore content, Uuid tenantId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var facts = await NativeOwnerHistory.ReadAsync<AccessPrincipalClassified>(events, owner, ct).ConfigureAwait(false);
        if (facts.Count != owner.Revision || facts.Count > 0 &&
            (owner.Latest is not { } latest || ContentDigest.OfJson(facts[^1]) != ContentDigest.OfJson(latest)))
            throw new ImmutableContentIntegrityException("The classification history differs from its hydrated owner cut.");
        var history = new List<AccessPrincipalClassificationView>(facts.Count);
        foreach (var fact in facts)
        {
            if (fact.DecisionContent.Schema != AccessReviewContent.DecisionSchema ||
                fact.DecisionContent.MediaType != ImmutableContentStoreExtensions.JsonMediaType ||
                fact.TenantId != tenantId || fact.PopulationId != owner.PopulationId ||
                !string.Equals(fact.ProviderSubjectId, owner.ProviderSubjectId, StringComparison.Ordinal) ||
                !NativeOwnerHistory.IsOwnRoot(owner, fact.Operation, nameof(ClassifyAccessPrincipal), (ulong)history.Count))
                throw new ImmutableContentIntegrityException("The classification source has another exact native scope or revision.");
            var decision = await AccessReviewContent.ReadAsync<AccessPrincipalClassificationView>(content, tenantId,
                fact.DecisionContent, ct).ConfigureAwait(false);
            if (decision.Sequence != history.Count + 1 || decision.ClassifiedBy != fact.Operation.Actor ||
                decision.ClassifiedAt != fact.Operation.AcceptedAt ||
                AccessClassificationRules.Validate(decision.Classification, decision.Rationale, decision.PersonId,
                    decision.ServiceIdentityId, decision.AccountableOwnerPersonId, decision.SharedJustification) is not null)
                throw new ImmutableContentIntegrityException("The classification body differs from its exact native decision.");
            history.Add(decision);
        }
        return history;
    }

    /// <summary>The decision history of every classifiable principal that has one, by exact provider subject id.</summary>
    public static async Task<IReadOnlyDictionary<string, IReadOnlyList<AccessPrincipalClassificationView>>> ReadAsync(
        IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content, Uuid tenantId, Uuid populationId,
        IEnumerable<AccessPrincipalFact> principals, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(principals);
        var histories = new Dictionary<string, IReadOnlyList<AccessPrincipalClassificationView>>(StringComparer.Ordinal);
        foreach (var principal in principals)
        {
            if (AccessReviewVocabulary.IsAccessStructure(principal.PrincipalKind))
                continue;
            var owner = await reader.HydrateAsync(new AccessPrincipalClassification(tenantId, populationId,
                principal.ProviderSubjectId), ct).ConfigureAwait(false);
            if (owner.Revision > 0)
                histories[principal.ProviderSubjectId] = await HistoryAsync(owner, events, content, tenantId, ct)
                    .ConfigureAwait(false);
        }

        return histories;
    }
}
