using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Services;

static class ExaminationManagementContacts
{
    const int MaximumContacts = 20;

    public static async ValueTask<RequestError?> ValidateAsync(IAggregateReader reader,
        Uuid tenantId, IReadOnlyList<Uuid> memberIds, CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || memberIds is null || memberIds.Count > MaximumContacts ||
            memberIds.Any(static id => id == Uuid.Empty) ||
            memberIds.Distinct().Count() != memberIds.Count)
            return Invalid();

        foreach (var memberId in memberIds)
        {
            var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct)
                .ConfigureAwait(false);
            if (!member.IsRegistered || member.IsSuspended || member.IsDeprovisioned ||
                member.Affiliation != "client_personnel")
                return Invalid();
        }

        return null;
    }

    static RequestError Invalid() => new(RequestErrorKind.Validation,
        "Management contacts must be unique, active client members of the examination tenant.");
}
