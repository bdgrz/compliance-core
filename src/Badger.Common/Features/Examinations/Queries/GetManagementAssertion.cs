using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.examinations.get-management-assertion", 1)]
public sealed record GetManagementAssertion(Uuid TenantId, Uuid ProgramId, Uuid ManagementAssertionId)
    : IRequest<ManagementAssertionView>, IProgramReadRequest, ICallable;
