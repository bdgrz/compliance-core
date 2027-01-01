using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.operations.get-management-review", 1)]
public sealed record GetManagementReview(Uuid TenantId, Uuid ProgramId, Uuid ManagementReviewId)
    : IRequest<ManagementReviewView>, IProgramReadRequest, ICallable;
