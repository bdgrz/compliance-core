using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Boundaries.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Boundaries.Rules;

public sealed class GovernedBoundaryReferenceValidator(IClientServiceActivity services,
    IApplicationInventoryActivity applications, ITechnologyInventoryActivity? inventory = null)
    : IBoundaryReferenceValidator
{
    public async ValueTask<Result> ValidateAsync(Uuid tenantId, Uuid programId, BoundaryContent content,
        CancellationToken ct = default)
    {
        if (content?.Entries is null)
            return Result.Success;
        foreach (var entry in content.Entries.Where(static entry => entry is { Unresolved: false }))
        {
            if (entry.GovernedRecordId is not { } id)
                return Result.Failure(new RequestError(RequestErrorKind.Validation,
                    "A governed scope reference requires a record ID."));
            switch (entry.SubjectType)
            {
                case "service":
                    if (!await services.IsActiveAsync(tenantId, programId, id, ct)
                            .ConfigureAwait(false))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed service reference is not active in this program."));
                    break;
                case "application":
                    if (!await applications.IsDeclaredAsync(tenantId, id, ct)
                            .ConfigureAwait(false))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed application reference is unavailable in this tenant."));
                    break;
                case "system_instance":
                    var state = await applications.GetInstanceStateAsync(tenantId, id, ct)
                        .ConfigureAwait(false);
                    if (state == SystemInstanceReferenceState.Pending)
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed system instance reference has not finished projecting. Retry the command.",
                            isTransient: true));
                    if (state != SystemInstanceReferenceState.Declared)
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed system instance reference is unavailable in this tenant. Retry after projection or correct the record ID."));
                    break;
                case "component" or "information" or "data_flow" or "location" or "process"
                    when inventory is not null:
                    if (!await inventory.IsActiveAsync(tenantId, entry.SubjectType, id, ct)
                            .ConfigureAwait(false))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed technology inventory reference is not active in this tenant."));
                    break;
                default:
                    return Result.Failure(new RequestError(RequestErrorKind.Validation,
                        "A governed scope reference requires its owning inventory to validate the record."));
            }
        }
        return Result.Success;
    }
}
