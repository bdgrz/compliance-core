using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>Bounded identity, revision and last change; private values remain verified immutable content.</summary>
public sealed record PersonHeader(Uuid TenantId, Uuid PersonId, long Revision, string ValuesSha256,
    ActorReference LastChangedBy, DateTimeOffset LastChangedAt);
