using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.auditor-requests.get-auditor-request", 1)]
public sealed record GetAuditorRequest(Uuid TenantId, Uuid ProgramId, Uuid AuditorRequestId)
    : IReadOnlyRequest, IRequest<AuditorRequestView>, IProgramReadRequest, ICallable;
