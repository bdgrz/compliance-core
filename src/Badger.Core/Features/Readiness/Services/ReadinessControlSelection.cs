using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Controls.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Versioning.Models;
namespace Badger.Features.Readiness.Services;

/// <summary>Reconstructs a control interval from lifecycle decisions known at the assessment instant.</summary>
static class ReadinessControlSelection
{
    public static ControlVersionView? EffectiveVersionAt(ControlReadSnapshot control, DateTimeOffset asOf)
    {
        var date = DateOnly.FromDateTime(asOf.UtcDateTime);
        var approvals = control.ReadApprovedVersionHistory()
            .Where(version => version.ApprovedAt <= asOf).ToArray();
        var retirements = control.ReadRetirementHistory()
            .Where(retirement => retirement.DecidedAt <= asOf).ToArray();
        foreach (var version in approvals.Reverse())
        {
            var successor = approvals.SingleOrDefault(candidate =>
                candidate.PredecessorVersionId == version.VersionId);
            var retirement = retirements.SingleOrDefault(candidate => candidate.VersionId == version.VersionId);
            var until = retirement?.EffectiveUntil ?? successor?.EffectiveFrom;
            if (new EffectiveInterval(version.EffectiveFrom, until).Contains(date))
                return version with
                {
                    EffectiveUntil = until,
                    Status = retirement is not null ? "retired" : successor is not null ? "superseded" : "approved",
                };
        }
        return null;
    }
}
