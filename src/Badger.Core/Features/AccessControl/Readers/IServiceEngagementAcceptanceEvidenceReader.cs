using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Readers;

/// <summary>
///     Resolves current, authoritative acceptance evidence for one exact client draft. Implementations must fail
///     closed unless partner-duty authority, the current directory and source revisions, and applicable ratified
///     rules are all proven from trusted read sources.
/// </summary>
public interface IServiceEngagementAcceptanceEvidenceReader
{
    ValueTask<Result<ServiceEngagementAcceptanceEvidence>> ReadCurrentAsync(Uuid tenantId, Uuid engagementId,
        Uuid actorUserId, CancellationToken ct);
}
