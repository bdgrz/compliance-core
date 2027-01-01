using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPackages.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-packages.list-audit-packages", 1)]
public sealed record ListAuditPackages(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AuditPackageSummaryView>>, IProgramReadRequest, ICallable;
