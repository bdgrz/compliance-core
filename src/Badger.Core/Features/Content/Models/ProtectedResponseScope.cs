using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Content.Models;

/// <summary>The authority scope authenticated with every encrypted original response.</summary>
public sealed record ProtectedResponseScope(string Realm, EventStreamAddress AffectedOwner,
    Uuid RootOperationId, ActorReference OriginalActor);
