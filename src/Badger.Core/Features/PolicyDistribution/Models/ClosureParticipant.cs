using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.PolicyDistribution.Models;

/// <summary>One participant a closure holds: the exact use requirement and the person whose results it pins.</summary>
sealed record ClosureParticipant(SourceUseRequirement Requirement, Uuid PersonId)
{
    /// <summary>The process target of the participant: the resource of its stream.</summary>
    public string Target => PolicyCampaignClosureEffects.TargetOf(Requirement);

    /// <summary>Reads the complete requirements and admitted results of a closure intent and joins them by participant.</summary>
    public static async Task<IReadOnlyList<ClosureParticipant>> ReadAsync(IImmutableContentStore content,
        Uuid tenantId, ClosureIntent intent, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(intent);
        var requirements = await PolicyCampaignContent.ReadManifestAsync<SourceUseRequirement>(content, tenantId,
            intent.SourceUses, ct).ConfigureAwait(false);
        var admitted = await PolicyCampaignContent.ReadManifestAsync<CampaignAdmittedResult>(content, tenantId,
            intent.AdmittedChildren, ct).ConfigureAwait(false);
        var people = admitted.Select(result => result.PersonId).Distinct().ToDictionary(
            person => PolicyCampaignParticipant.StreamOf(tenantId, intent.ParentId, person), person => person);
        return requirements.Select(requirement => new ClosureParticipant(requirement,
            people.TryGetValue(requirement.SourceOwner, out var person)
                ? person
                : throw new ImmutableContentIntegrityException(
                    "A closure requirement names a participant without an admitted result."))).ToArray();
    }
}
