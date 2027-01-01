using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.NativeOperations.Contracts;

/// <summary>Observes a real committed/replayed native first response without reading or deciding domain authority.</summary>
public interface INativeOperationTransportObserver
{
    RequestError? ClassifyFailure(AcceptedOperationBinding binding, IExecutionContext context,
        ImmutableContentIntegrityException exception) => null;
    void Observe(AcceptedOperationBinding binding, IExecutionContext context, AcceptedAppendResult accepted);
}
