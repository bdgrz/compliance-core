using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AdvisorCollaboration.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.advisor-collaboration.get-advisor-request", 1)]
public sealed record GetAdvisorRequest(Uuid TenantId, Uuid ProgramId, Uuid AdvisorRequestId)
    : IReadOnlyRequest, IRequest<AdvisorRequestView>, IProgramReadRequest, ICallable;
