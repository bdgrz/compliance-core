using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

/// <summary>The approved version whose effective interval contains the date.</summary>
[Discriminator("bdgrz.policy.version.effective.get", 1)]
public sealed record GetEffectivePolicyVersion(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    DateOnly EffectiveOn)
    : IReadOnlyRequest, IRequest<PolicyVersionView>, IProgramReadRequest, ICallable;
