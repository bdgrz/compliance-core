using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Checks the active advisor assignment or guest grant for an exact handoff source.</summary>
public interface IAdvisorSharedSourceAuthorization
{
    ValueTask<bool> CanReadSelectedSourceAsync(Uuid tenantId, Uuid programId, Uuid handoffId,
        AdvisorRecordVersion sourceVersion, Uuid userId, CancellationToken ct = default);
}
