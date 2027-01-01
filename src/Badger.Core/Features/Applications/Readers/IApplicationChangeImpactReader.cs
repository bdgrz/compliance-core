using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Queries;
namespace Badger.Features.Applications.Readers;

public interface IApplicationChangeImpactReader
{
    ValueTask<Result<ApplicationChangePreview>> ReadAsync(PreviewApplicationChange request,
        Uuid userId, CancellationToken ct);
}

/// <summary>Trusted worker-only reread of retirement impact; it is never exposed as a transport.</summary>
public interface IApplicationImportRetirementImpactReader
{
    ValueTask<Result<ApplicationChangePreview>> ReadForImportWorkerAsync(
        PreviewApplicationChange request, CancellationToken ct);
}
