using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Projections;

/// <summary>A captured read-side inventory of one program's evidence requests; this is never retained as command state.</summary>
public sealed class EvidenceRequestSnapshot(IReadOnlyList<EvidenceRequestView> requests)
{
    /// <summary>Every request of the program in the order opened.</summary>
    public IReadOnlyList<EvidenceRequestView> Requests { get; } = requests;

    /// <summary>The request, or null when the program has no such request.</summary>
    public EvidenceRequestView? Find(Uuid requestId) =>
        Requests.FirstOrDefault(request => request.EvidenceRequestId == requestId);

    /// <summary>Every request in the order opened.</summary>
    public IReadOnlyList<EvidenceRequestView> ReadAll() => Requests;

    /// <summary>The requests that are fulfilled right now.</summary>
    public IReadOnlySet<Uuid> FulfilledIds() => Requests
        .Where(static request => request.Status == EvidenceRequest.Fulfilled)
        .Select(static request => request.EvidenceRequestId).ToHashSet();
}
