using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.Evidence.Queries;

[Discriminator("bdgrz.evidence.support.get", 1)]
public sealed record GetEvidenceSupport(Uuid TenantId, Uuid ProgramId, Uuid EvidenceSupportId)
    : IReadOnlyRequest, IRequest<EvidenceSupportStatusView>, IProgramReadRequest, ICallable;
