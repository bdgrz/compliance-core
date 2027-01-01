using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.method.version.get", 1)]
public sealed record GetRiskMethodVersion(Uuid TenantId, Uuid ProgramId, long Version)
    : IReadOnlyRequest, IRequest<RiskMethodVersionView>, IProgramScopedRequest, ICallable;
