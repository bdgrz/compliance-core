using Cntryl.Portia;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

[Discriminator("bdgrz.policy.get", 1)]
public sealed record GetPolicy(Uuid TenantId, Uuid ProgramId, Uuid PolicyId)
    : IReadOnlyRequest, IRequest<PolicyView>, IProgramReadRequest, ICallable;
