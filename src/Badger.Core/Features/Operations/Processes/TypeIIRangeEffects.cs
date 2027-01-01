using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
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
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Operations.Processes;

/// <summary>Deterministic identities and provenance of the Type II range process.</summary>
static class TypeIIRangeEffects
{
    public const string ProcessName = "TypeIIRangeProcess";

    /// <summary>The wire name of the purpose of every Type II range reservation.</summary>
    public const string Purpose = "type_ii_observation_range";

    /// <summary>The only source generation of an opening or amendment; a rejected one is never retried.</summary>
    public const long Generation = 1;

    /// <summary>The command id the process driver derives for a receiver step of the root opening or amendment.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string receiver, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{receiver}", "-", episode);

    /// <summary>Provenance of a receiver fact: it copies the root header of the frozen range intent.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        TypeIIRangeIntent intent, EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        SourceUseReceiverSupport.Child(commandId, commandKind, causationEventId, intent.Header, owner, acceptedAt);

    /// <summary>The reservation key of the new range of an operation of one period on one calendar.</summary>
    public static ReservationKey KeyOf(Uuid operationId, EventStreamAddress period, EventStreamAddress calendar) =>
        new(operationId, period, Generation, calendar, Purpose);
}
