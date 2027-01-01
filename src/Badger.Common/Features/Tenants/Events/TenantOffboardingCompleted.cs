using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>Records the TenantOffboardingCompleted domain fact for one tenant-owned subject revision.</summary>
[Discriminator("bdgrz.tenants.tenant-offboarding-completed", 1)]
public sealed record TenantOffboardingCompleted(
    Uuid TenantId,
    Uuid SubjectId,
    long Revision,
    Uuid? ActorMemberId,
    DateTimeOffset OccurredAt) : DomainEvent;
