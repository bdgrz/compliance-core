using Cntryl.Portia;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Risks.Models;
namespace Bdgrz.Compliance.Features.Risks.Queries;

[Discriminator("bdgrz.risk.method.version.get", 1)]
public sealed record GetRiskMethodVersion(Uuid TenantId, Uuid ProgramId, long Version)
    : IReadOnlyRequest, IRequest<RiskMethodVersionView>, IProgramScopedRequest, ICallable;
