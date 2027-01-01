using Cntryl.Portia;

namespace Badger.Tests.Testing;

public static class ReactorEffectIds
{
    static readonly Uuid NamespaceId = Uuid.Parse("ce4a09f3-4a0d-4d45-85ad-c65a6c976a02",
        System.Globalization.CultureInfo.InvariantCulture);

    public static Uuid Create(DomainEventRecord source, string effectName) =>
        Uuid.CreateVersion5(NamespaceId, $"{source.Event.Metadata.EventId}:{effectName}");
}
