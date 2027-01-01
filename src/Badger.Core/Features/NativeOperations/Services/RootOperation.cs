using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.NativeOperations.Services;

/// <summary>Builds the provenance of a public command that is the root operation of its own first owner.</summary>
public static class RootOperation
{
    /// <summary>The episode of every first-owner operation of a public command.</summary>
    public const string InitialEpisode = "initial";

    /// <summary>
    /// The provenance of a root operation whose first, affected and expected-revision owner is the same stream.
    /// <paramref name="expectedRevision"/> is null for a creation that has no caller revision.
    /// </summary>
    public static OperationProvenance Provenance(Uuid logicalId, string commandKind, EventStreamAddress owner,
        ActorReference actor, long? expectedRevision, string authoredIntentSha256, DateTimeOffset acceptedAt)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(actor);
        if (expectedRevision is < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision), "An expected revision cannot be negative.");
        return new OperationProvenance(logicalId, logicalId, null, commandKind, actor, owner, InitialEpisode,
            expectedRevision is { } revision ? (ulong)revision : null, authoredIntentSha256, acceptedAt, owner, owner);
    }
}
