using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Applications.Models;

/// <summary>Keeps the current indexed entries for one Control draft without tenant-wide scans.</summary>
sealed record ControlDraftReferenceState(Uuid TenantId, Uuid ControlId, Uuid ProgramId,
    string Identifier, long Revision, IReadOnlyList<Uuid> EntryIds);
