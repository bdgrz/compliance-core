using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Queries;

[Discriminator("bdgrz.finding.get", 1)]
public sealed record GetFinding(Uuid TenantId, Uuid ProgramId, Uuid FindingId)
    : IReadOnlyRequest, IRequest<FindingView>, IProgramReadRequest, ICallable;
