using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
namespace Badger.Features.PolicyDistribution.Processes;

/// <summary>Deterministic identities and frozen terms of the campaign closure process.</summary>
static class PolicyCampaignClosureEffects
{
    public const string ProcessName = "PolicyCampaignClosureProcess";

    /// <summary>The command id the process driver derives for a receiver step of the root closure.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string receiver, string? target, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{receiver}", target ?? "-", episode);

    /// <summary>The key of a participant's closure use: stable for every effect of the operation.</summary>
    public static ReservationKey UseKey(Uuid rootOperationId, EventStreamAddress firstOwner, long generation,
        EventStreamAddress participant) => new(rootOperationId, firstOwner, (ulong)generation, participant,
        SourceUseReservations.PurposeName(SourceUsePurpose.CampaignClosure));

    /// <summary>The process target of a participant: the resource of its stream, which is unique per person.</summary>
    public static string TargetOf(SourceUseRequirement requirement) => requirement.SourceOwner.Resource;
}
