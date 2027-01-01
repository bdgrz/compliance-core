using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Commands;

[Discriminator("bdgrz.workforce.service-identity.review", 1)]
public sealed record ReviewServiceIdentity(Uuid TenantId, Uuid ServiceIdentityId, long ExpectedRevision, DateOnly NextReviewDate, string? Notes = null)
    : IRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
