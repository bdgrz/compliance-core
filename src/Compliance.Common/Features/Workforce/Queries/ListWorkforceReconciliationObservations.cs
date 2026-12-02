using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.Workforce.Contracts;
using Bdgrz.Compliance.Features.Remediation.Models;
using Bdgrz.Compliance.Features.Workforce.Models;
namespace Bdgrz.Compliance.Features.Workforce.Queries;

/// <summary>
///     Lists missing, duplicate, conflicting, stale, and access-only roster observations, ordered by
///     observation ID. <c>Kind</c> and <c>Status</c> (<c>open</c>, <c>resolved</c>,
///     <c>dismissed</c>) optionally narrow the list.
/// </summary>
[Discriminator("bdgrz.workforce.reconciliation.list", 1)]
public sealed record ListWorkforceReconciliationObservations(Uuid TenantId, string? Kind = null,
    string? Status = null, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<WorkforceReconciliationObservationView>>, IWorkforceRequest, ICallable;
