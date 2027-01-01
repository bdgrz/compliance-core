using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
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
using Badger.Features.Applications.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Applications.Processes;

/// <summary>Deterministic identities, stream keys and provenance of <c>ApplicationImportExecutionProcess</c>.</summary>
static class ApplicationImportEffects
{
    public const string ProcessName = "ApplicationImportExecutionProcess";

    /// <summary>The only source generation of a batch: a failed or canceled batch is never retried under another.</summary>
    public const long Generation = 1;

    /// <summary>Stream area of every canonical import source.</summary>
    public const string SourceArea = ApplicationImportSource.Area;

    /// <summary>Stream area of every declared application target.</summary>
    public const string TargetArea = DeclaredApplication.Area;

    /// <summary>The command id the process driver derives for a receiver step of a root source fact.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string receiver, string target, string episode) =>
        EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{receiver}", target, episode);

    /// <summary>Provenance of a receiver fact: it copies the root header of the frozen intent.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        ImportFrozenPlanIntent intent, EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        SourceUseReceiverSupport.Child(commandId, commandKind, causationEventId, intent.Header, owner, acceptedAt);

    /// <summary>Provenance of a target receiver fact: it copies the root header of the frozen plan.</summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        DurableIntentHeader header, EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        SourceUseReceiverSupport.Child(commandId, commandKind, causationEventId, header, owner, acceptedAt);

    /// <summary>The canonical process target key of a declared application, ordered by unsigned UTF-8 bytes.</summary>
    public static string TargetKey(Uuid applicationId) =>
        $"{TargetArea}/{applicationId.ToString()}";

    /// <summary>The canonical process target key of a source stream.</summary>
    public static string SourceKey(EventStreamAddress source) => $"{source.Area}/{source.Resource}";

    /// <summary>Parses a process target key into its area and resource id.</summary>
    public static (string Area, Uuid Resource)? ParseKey(string key)
    {
        var slash = key.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 && Uuid.TryParse(key[(slash + 1)..], CultureInfo.InvariantCulture, out var resource)
            ? (key[..slash], resource)
            : null;
    }

    /// <summary>The deterministic identity of a staged row.</summary>
    public static Uuid RowId(Uuid batchId, int rowNumber) =>
        Uuid.CreateVersion5(batchId, rowNumber.ToString(CultureInfo.InvariantCulture));

    /// <summary>The deterministic identity of the application a create-new row declares.</summary>
    public static Uuid CreatedApplicationId(Uuid batchId, Uuid rowId) =>
        Uuid.CreateVersion5(batchId, $"application_import_target:{rowId}");

    /// <summary>The deterministic identity of a retirement row of a source claim.</summary>
    public static Uuid RetirementRowId(Uuid batchId, Uuid claimId) =>
        Uuid.CreateVersion5(batchId, $"application_import_retirement:{claimId}");

    /// <summary>The deterministic identity of the source claim of one source record.</summary>
    public static Uuid SourceClaimId(Uuid sourceId, string sourceRecordId) =>
        Uuid.CreateVersion5(sourceId, $"application_import_claim:{sourceRecordId}");

    /// <summary>The logical id of the provisional effect fact of one row; the first row carries the command id itself.</summary>
    public static Uuid EffectLogicalId(Uuid commandId, int index, Uuid rowId) =>
        index == 0 ? commandId : Uuid.CreateVersion5(commandId, $"application_import_effect:{rowId}");
}
