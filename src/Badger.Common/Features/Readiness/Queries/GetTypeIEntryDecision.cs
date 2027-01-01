using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
using Cntryl.Portia;

namespace Badger.Features.Readiness.Queries;

[Discriminator("bdgrz.readiness.type_i_entry.get", 1)]
public sealed record GetTypeIEntryDecision(Uuid TenantId, Uuid ProgramId, Uuid DecisionId)
    : IRequest<TypeIEntryDecisionRecord>, IProgramReadRequest, ICallable;
