using Cntryl.Portia;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Risks.Models;
namespace Bdgrz.Compliance.Features.Risks.Queries;

[Discriminator("bdgrz.risk.method.get", 1)]
public sealed record GetRiskMethod(Uuid TenantId, Uuid ProgramId)
    : IReadOnlyRequest, IRequest<RiskMethodVersionView>, IProgramScopedRequest, ICallable;
