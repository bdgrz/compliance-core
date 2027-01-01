using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

[Discriminator("bdgrz.policy.decisions.list", 1)]
public sealed record ListPolicyDecisions(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<PolicyDecisionView>>, IProgramReadRequest, ICallable;
