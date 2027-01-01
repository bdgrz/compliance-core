using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Incidents.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.incidents.list-compliance-incidents", 1)]
public sealed record ListComplianceIncidents(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ComplianceIncidentSummaryView>>, IProgramReadRequest, ICallable;
