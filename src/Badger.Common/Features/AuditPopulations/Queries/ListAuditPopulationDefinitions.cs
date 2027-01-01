using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPopulations.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-populations.list-audit-population-definitions", 1)]
public sealed record ListAuditPopulationDefinitions(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<AuditPopulationDefinitionView>>, IProgramReadRequest, ICallable;
