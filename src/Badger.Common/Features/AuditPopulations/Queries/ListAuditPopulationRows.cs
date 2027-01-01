using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-populations.list-audit-population-rows", 1)]
public sealed record ListAuditPopulationRows(Uuid TenantId, Uuid ProgramId, Uuid AuditPopulationId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<AuditPopulationRowView>>, IProgramReadRequest, ICallable;
