using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Services;

/// <summary>
///     Resolves which finding a committed fact of the finding or corrective action owners concerns. Finding work is
///     derived from the authoritative owners at projection time, so every fact that can change it names its finding and
///     nothing else changes it.
/// </summary>
static class FindingWorkScope
{
    public static async ValueTask<(Uuid TenantId, Uuid ProgramId, Uuid FindingId)?> OfAsync(DomainEvent fact,
        FindingReader findings, CancellationToken ct)
    {
        switch (fact)
        {
            case FindingRaisedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingRevisedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingAnalysisRevised ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingClosureProposed ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingClosureWithdrawn ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingClosureReturned ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingAcceptanceLinkedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingClosedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingReopenedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case CorrectiveActionAddedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case CorrectiveActionCompletedV2 ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case CorrectiveActionCancelled ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case CorrectiveActionChanged ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case FindingCorrectiveActionResolved ev:
                return (ev.TenantId, ev.ProgramId, ev.FindingId);
            case CorrectiveActionAdmitted ev:
                var tenant = Uuid.Parse(ev.Owner.Realm, System.Globalization.CultureInfo.InvariantCulture);
                var (intent, authored) = await findings.ReadAdmissionAsync(tenant, ev, ct).ConfigureAwait(false);
                return (tenant, authored.ProgramId, intent.ParentId);
            default:
                return null;
        }
    }
}
