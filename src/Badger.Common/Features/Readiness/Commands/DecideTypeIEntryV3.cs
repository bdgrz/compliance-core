using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;

namespace Badger.Features.Readiness.Commands;

/// <summary>An Org Admin's immutable decision on any exact complete assessment.</summary>
[Discriminator("bdgrz.readiness.type_i_entry.decide", 3)]
public sealed record DecideTypeIEntryV3(Uuid DecisionId, Uuid TenantId, Uuid ProgramId,
    Uuid AssessmentId, string Outcome, string Rationale)
    : IRequest<TypeIEntryDecisionRecord>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
