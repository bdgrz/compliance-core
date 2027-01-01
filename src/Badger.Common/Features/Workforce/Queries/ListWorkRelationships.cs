using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Remediation.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Lists work relationships ordered by source worker ID, with restricted fields redacted.</summary>
[Discriminator("bdgrz.workforce.work-relationship.list", 1)]
public sealed record ListWorkRelationships(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<WorkRelationshipView>>, IWorkforceRequest, ICallable;
