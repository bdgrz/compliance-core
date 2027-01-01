using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evidence.Queries;

[Discriminator("bdgrz.evidence.request.get", 1)]
public sealed record GetEvidenceRequest(Uuid TenantId, Uuid ProgramId, Uuid EvidenceRequestId)
    : IReadOnlyRequest, IRequest<EvidenceRequestView>, IProgramReadRequest, ICallable;
