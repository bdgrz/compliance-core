using Cntryl.Portia;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Incidents.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.incidents.get-compliance-incident", 2)]
public sealed record GetComplianceIncident(Uuid TenantId, Uuid ProgramId, Uuid IncidentId)
    : IReadOnlyRequest, IRequest<ComplianceIncidentView>, IProgramReadRequest, ICallable;
