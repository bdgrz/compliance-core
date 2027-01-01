using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditPackages.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditPackages.Projections;

static class AuditPackageDirectorySchema
{
    // UpdatedAt is pinned to the creation fact in this identity-only directory and is never replaced by lifecycle data.
    public static readonly KvDirectoryIndex<AuditPackageSummaryView> ByProgramCreated = new(
        "by_program_created", 1, static package =>
        [
            package.ProgramId.ToString(),
            package.UpdatedAt.UtcTicks.ToString("D20", CultureInfo.InvariantCulture),
            package.AuditPackageId.ToString(),
        ]);

    public static readonly KvDirectory<AuditPackageSummaryView, Uuid> Packages = new("packages",
        ComplianceCoreJsonContext.Default.AuditPackageSummaryView, static package => package.AuditPackageId,
        static id => [id.ToString()], [ByProgramCreated]);
}
