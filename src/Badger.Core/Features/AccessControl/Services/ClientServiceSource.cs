using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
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
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AccessControl.Services;

/// <summary>Verifies the actual native source tuple before a client preview reaction has effects.</summary>
static class ClientServiceSource
{
    public static async Task VerifyAsync(ISourceFactResolver sources, IImmutableContentStore content,
        EventStreamAddress stream, ulong offset, ClientIndependenceEvaluationAdmitted trigger, CancellationToken ct)
    {
        if (!Uuid.TryParse(stream.Realm, out var tenant) || stream != new ClientServiceIndependence(tenant).Stream ||
            trigger.Metadata is null || trigger.Metadata.AggregateId != new ClientServiceIndependence(tenant).Id ||
            trigger.Operation.Owner != stream)
            throw new SourceFactVerificationException("A preview source requires its exact native client-owner scope.");
        var (_, actual, _) = await SourceFactProofs.BuildAsync<ClientIndependenceEvaluationAdmitted>(sources, content,
            stream.Realm, NativeFactReference.Of(stream, trigger), offset, ct).ConfigureAwait(false);
        if (actual.Metadata != trigger.Metadata || ContentDigest.Sha256(actual, typeof(ClientIndependenceEvaluationAdmitted)) !=
            ContentDigest.Sha256(trigger, typeof(ClientIndependenceEvaluationAdmitted)))
            throw new SourceFactVerificationException("The client preview checkpoint differs from its committed payload and complete metadata.");
    }
}
