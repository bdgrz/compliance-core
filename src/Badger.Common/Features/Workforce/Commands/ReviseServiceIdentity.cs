using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>Retired generic mutation contract; the registered handler directs callers to named commands.</summary>
[Discriminator("bdgrz.workforce.service-identity.revise", 1)]
public sealed record ReviseServiceIdentity(Uuid TenantId, Uuid ServiceIdentityId,
    long ExpectedRevision, string DisplayName, string IdentityKind, string Purpose,
    string OwnerKind, Uuid OwnerId, DateOnly ReviewBy, string LifecycleStatus,
    string? Environment = null, DateOnly? ExpiresOn = null) : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
