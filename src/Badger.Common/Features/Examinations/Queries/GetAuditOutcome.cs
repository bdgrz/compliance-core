using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.examinations.get-audit-outcome", 1)]
public sealed record GetAuditOutcome(Uuid TenantId, Uuid ProgramId, Uuid AuditOutcomeId)
    : IRequest<AuditOutcomeView>, IProgramReadRequest, ICallable;
