using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Processes;

/// <summary>Deterministic identities and provenance of the firm staff registration process.</summary>
static class FirmStaffEffects
{
    public const string ProcessName = "FirmStaffRegistrationProcess";

    /// <summary>The only generation of a registration; a rejected registration is never retried.</summary>
    public const long Generation = 1;

    /// <summary>The command id the process driver derives for a receiver step of the root registration.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string receiver, string? target, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{receiver}", target ?? "-", episode);

    /// <summary>Provenance of a receiver fact: it copies the root header of the frozen registration intent.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        FirmStaffRegistrationIntent intent, EventStreamAddress owner, DateTimeOffset acceptedAt) => new(commandId,
        intent.Header.RootOperationId, causationEventId, commandKind, intent.Header.OriginalActor, owner,
        intent.Header.Episode, intent.Header.OriginalExpectedRevision, intent.Header.AuthoredIntentSha256, acceptedAt,
        owner, owner, intent.Header.FirstOwner);
}
