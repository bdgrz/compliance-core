using System.Reflection;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.SourceFacts.History;

/// <summary>
/// The persisted kind of a domain event: its wire discriminator name and version (<c>name@version</c>). C# type names
/// never enter proofs, so renaming a class cannot invalidate a stored proof; changing the wire contract does.
/// </summary>
public static class EventKind
{
    /// <summary>Returns <c>name@version</c> from the event type's <see cref="DiscriminatorAttribute"/>.</summary>
    public static string Of(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        var discriminator = eventType.GetCustomAttribute<DiscriminatorAttribute>()
            ?? throw new InvalidOperationException($"{eventType.FullName} declares no [Discriminator].");
        return $"{discriminator.Name}@{discriminator.Version}";
    }

    /// <summary>Returns the kind of a concrete event instance.</summary>
    public static string Of(DomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return Of(domainEvent.GetType());
    }
}
