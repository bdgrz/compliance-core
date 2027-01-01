using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Controls.Queries;

[Discriminator("bdgrz.control.decision.get", 1)]
public sealed record GetControlDecision(Uuid TenantId, Uuid ProgramId, Uuid ControlId, Uuid DecisionId)
    : IReadOnlyRequest, IRequest<ControlDecisionView>, IProgramScopedRequest, ICallable;
