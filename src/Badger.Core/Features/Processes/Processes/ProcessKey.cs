using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Processes.Processes;

/// <summary>Identity of one durable process record, bound to its concrete committed root fact.</summary>
public sealed record ProcessKey(string ProcessKind, string Realm, Uuid RootOperationId, Uuid SourceId)
{
    /// <summary>Derives a stable source identity without assuming logical operation ids are unique across owners.</summary>
    public static ProcessKey ForRoot(string processKind, Uuid rootOperationId, NativeFactReference source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processKind);
        ArgumentNullException.ThrowIfNull(source);
        return new ProcessKey(processKind, source.Stream.Realm, rootOperationId,
            AggregateIdentity.Create("ProcessRecord", source.Stream.ToString(), source.EventId));
    }
}
