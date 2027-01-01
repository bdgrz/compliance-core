using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.examinations.get-type-i-i-plan", 1)]
public sealed record GetTypeIIPlan(Uuid TenantId, Uuid ProgramId, Uuid TypeIIPlanId)
    : IRequest<TypeIIPlanView>, IProgramReadRequest, ICallable;
