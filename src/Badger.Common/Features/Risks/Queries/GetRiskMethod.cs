using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.method.get", 1)]
public sealed record GetRiskMethod(Uuid TenantId, Uuid ProgramId)
    : IReadOnlyRequest, IRequest<RiskMethodVersionView>, IProgramScopedRequest, ICallable;
