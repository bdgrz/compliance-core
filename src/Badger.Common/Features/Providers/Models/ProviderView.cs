using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Providers.Models;

/// <summary>An authored historical fact, not an approved ProviderVersion.</summary>
public sealed record ProviderView(Uuid TenantId, Uuid ProviderId, long Revision,
    ProviderContent Content, string SourceKind, string Lifecycle,
    IReadOnlyList<string> Unresolved, ActorReference RecordedBy, DateTimeOffset RecordedAt);
