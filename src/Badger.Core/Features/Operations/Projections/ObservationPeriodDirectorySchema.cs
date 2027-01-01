using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessReviews.Models;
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
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Projections;

static class ObservationPeriodDirectorySchema
{
    // OpenedAt is pinned to the creation fact in this identity-only directory and is never replaced by lifecycle data.
    public static readonly KvDirectoryIndex<ObservationPeriodIdentity> ByProgramOpened = new(
        "by_program_opened", 1, static package =>
        [
            package.ProgramId.ToString(),
            package.OpenedAt.UtcTicks.ToString("D20", CultureInfo.InvariantCulture),
            package.ObservationPeriodId.ToString(),
        ]);

    public static readonly KvDirectory<ObservationPeriodIdentity, Uuid> Periods = new("periods",
        ComplianceCoreJsonContext.Default.ObservationPeriodIdentity, static package => package.ObservationPeriodId,
        static id => [id.ToString()], [ByProgramOpened]);
    public readonly record struct CloseKey(Uuid CloseId, Uuid PeriodId);
    public static readonly KvDirectoryIndex<ObservationPeriodCloseIdentity> ByProgramClose = new(
        "by_program_close", 1, static close => [close.ProgramId.ToString(), close.CloseId.ToString(), close.PeriodId.ToString()]);
    public static readonly KvDirectory<ObservationPeriodCloseIdentity, CloseKey> Closes = new("closes",
        ComplianceCoreJsonContext.Default.ObservationPeriodCloseIdentity, static close => new CloseKey(close.CloseId, close.PeriodId),
        static key => [key.CloseId.ToString(), key.PeriodId.ToString()], [ByProgramClose]);
}
