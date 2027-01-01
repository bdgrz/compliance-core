using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.examinations.get-type-i-baseline", 1)]
public sealed record GetTypeIBaseline(Uuid TenantId, Uuid ProgramId, Uuid TypeIBaselineId)
    : IReadOnlyRequest, IRequest<TypeIBaselineView>, IProgramReadRequest, ICallable;
