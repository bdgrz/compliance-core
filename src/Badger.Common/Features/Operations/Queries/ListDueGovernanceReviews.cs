using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.operations.list-due-governance-reviews", 1)]
public sealed record ListDueGovernanceReviews(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<GovernanceReviewDueView>>, IProgramReadRequest, ICallable;
