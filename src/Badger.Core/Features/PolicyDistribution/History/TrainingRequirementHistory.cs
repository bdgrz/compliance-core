using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.History;

/// <summary>Verifies original immutable requirement versions outside the compact command owner.</summary>
public static class TrainingRequirementHistory
{
    /// <summary>Reads the complete fact history at the owner's exact physical/native cut.</summary>
    public static async Task<IReadOnlyList<TrainingRequirementDefined>> FactsAsync(IDomainEventReader events,
        TrainingRequirement owner, CancellationToken ct = default)
    {
        var facts = await NativeOwnerHistory.ReadAsync<TrainingRequirementDefined>(events, owner, ct).ConfigureAwait(false);
        if (facts.Count != owner.CurrentVersion || facts.Count > 0 &&
            (owner.Latest is not { } latest || ContentDigest.OfJson(facts[^1]) != ContentDigest.OfJson(latest)))
            throw new ImmutableContentIntegrityException("The requirement history differs from its hydrated native cut.");
        for (var index = 0; index < facts.Count; index++)
        {
            var fact = facts[index];
            if (fact.TenantId.ToString() != owner.Stream.Realm || fact.RequirementId != owner.Id ||
                fact.ProgramId != owner.ProgramId || fact.Identifier != owner.Identifier || fact.Version != index + 1 ||
                fact.FirstResponse is null || fact.OperationResult is null || fact.DefineRequestId != fact.Operation.LogicalId ||
                fact.Actor != fact.Operation.Actor || fact.ChangedAt != fact.Operation.AcceptedAt ||
                !NativeOwnerHistory.IsOwnRoot(owner, fact.Operation,
                    index == 0 ? nameof(DefineTrainingRequirement) : nameof(ReviseTrainingRequirement),
                    index == 0 ? null : (ulong)index))
                throw new ImmutableContentIntegrityException("The requirement history has another original root, scope or version.");
        }
        return facts;
    }

    /// <summary>Composes all original version bodies at the captured native source cut.</summary>
    public static async Task<IReadOnlyList<TrainingRequirementView>> ReadAsync(IAggregateReader reader,
        IDomainEventReader events, IImmutableContentStore content, Uuid tenant, Uuid program, Uuid requirement,
        CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new TrainingRequirement(tenant, requirement), ct).ConfigureAwait(false);
        if (!owner.IsDefined || owner.ProgramId != program)
            return [];
        var facts = await FactsAsync(events, owner, ct).ConfigureAwait(false);
        var versions = new List<TrainingRequirementView>(facts.Count);
        foreach (var fact in facts)
            versions.Add(await TrainingRequirementRules.ViewAsync(content, fact, owner.CurrentVersion, ct).ConfigureAwait(false));
        return versions;
    }
}
