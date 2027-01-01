using Cntryl.Portia;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

[Discriminator("bdgrz.policy.version.get", 1)]
public sealed record GetPolicyVersion(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long Version)
    : IReadOnlyRequest, IRequest<PolicyVersionView>, IProgramReadRequest, ICallable;
