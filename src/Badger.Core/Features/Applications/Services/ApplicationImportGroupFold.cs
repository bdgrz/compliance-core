using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Services;

/// <summary>
///     Folds the frozen rows of one target group, in original row order, against the group's single baseline.
///     Create establishes revision one, a link neither overwrites the application nor advances its revision, and a
///     retirement advances it once. The baseline is compared once; every later row is compared against the candidate
///     the earlier rows produce, never against a repeated baseline.
/// </summary>
static class ApplicationImportGroupFold
{
    public static Result<IReadOnlyList<long>> Fold(bool created, bool retired, long revision,
        IReadOnlyList<ApplicationImportPlannedRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var outcomes = new List<long>(rows.Count);
        foreach (var row in rows)
        {
            switch (row.Decision)
            {
                case "create_new" when !created && !retired && revision == 0 && row.ExpectedApplicationRevision is null:
                    (created, revision) = (true, 1);
                    break;
                case "link_existing" when created && !retired && row.ExpectedApplicationRevision == revision:
                    break;
                case "retire" when created && !retired && row.ExpectedApplicationRevision == revision:
                    (retired, revision) = (true, revision + 1);
                    break;
                default:
                    return Result<IReadOnlyList<long>>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The governed import target changed after its frozen plan."));
            }

            outcomes.Add(revision);
        }

        return Result<IReadOnlyList<long>>.Success(outcomes.AsReadOnly());
    }
}
