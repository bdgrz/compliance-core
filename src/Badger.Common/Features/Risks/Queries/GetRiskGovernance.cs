using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Queries;

[Discriminator("bdgrz.risk.governance.get", 1)]
public sealed record GetRiskGovernance(Uuid TenantId, Uuid ProgramId, Uuid RiskId)
    : IReadOnlyRequest, IRequest<RiskGovernanceView>, IProgramScopedRequest, ICallable;
